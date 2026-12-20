using System.IO;
using WtReplayStats.Models;

namespace WtReplayStats.Parsing;

/// <summary>
/// Parseur de replays War Thunder (.wrpl) :
/// en-tête fixe, bloc mission BLK (m_set), bloc résultats BLK (rez) et playersInfo.
/// </summary>
public static class ReplayParser
{
    public static ReplayMatch ParseFile(string path, BrDatabase brDb)
    {
        var data = File.ReadAllBytes(path);
        return ParseData(Path.GetFileName(path), new FileInfo(path).Length, data, brDb);
    }

    public static ReplayMatch ParseData(string fileName, long fileSize, byte[] data, BrDatabase brDb)
    {
        var header = ReplayHeader.Parse(data);
        var match = new ReplayMatch
        {
            FileName = fileName,
            FileSizeBytes = fileSize,
            ReplayVersion = header.Version,
            StartTimeUtc = DateTimeOffset.FromUnixTimeSeconds(header.StartTime).UtcDateTime,
            Level = header.Level,
            MapName = PrettifyMapName(header.Level),
            MissionPath = header.LevelSettings,
            BattleType = header.BattleType,
            Mode = header.Difficulty,
            SessionKind = SessionKindName(header.SessionType),
            Environment = header.Environment,
            Visibility = header.Visibility,
            BattleClass = header.BattleClass,
            TimeLimitMin = header.TimeLimitMin,
            ScoreLimit = header.ScoreLimit,
            StatusRaw = "",
            AuthorName = "",
            AuthorUserId = "",
        };

        // Bloc mission (m_set) : BLK FAT juste après l'en-tête + 2 octets
        int mSetStart = ReplayHeader.HeaderLength + 2;
        int mSetSize = (int)header.SettingsSize;
        if (mSetSize > 0 && mSetStart + mSetSize <= data.Length && data[mSetStart] == 0x01)
        {
            try
            {
                var mSet = BlkReader.ParseFat(data.AsSpan(mSetStart, mSetSize).ToArray());
                var allowed = mSet.Child("allowedUnitTypes");
                if (allowed is not null)
                {
                    match = match with
                    {
                        TanksAllowed = allowed.Bool("isTanksAllowed") ?? false,
                        PlanesAllowed = allowed.Bool("isAirplanesAllowed") ?? false,
                        ShipsAllowed = allowed.Bool("isShipsAllowed") ?? false,
                        HelicoptersAllowed = allowed.Bool("isHelicoptersAllowed") ?? false,
                    };
                }
            }
            catch (InvalidDataException)
            {
                // bloc mission illisible : on continue avec les informations de l'en-tête
            }
        }

        // Résultats de fin de partie (rez) : BLK FAT à rez_offset
        bool isServerReplay = header.RezOffset == 0 || header.RezOffset >= (ulong)data.Length;
        if (isServerReplay)
            return match with { IsServerReplay = true };

        BlkBlock rez;
        try
        {
            rez = BlkReader.ParseFat(data.AsSpan((int)header.RezOffset).ToArray());
        }
        catch (InvalidDataException)
        {
            return match with { IsServerReplay = true, ParseError = "Bloc de résultats illisible" };
        }

        var players = ExtractPlayers(rez, brDb, match.Mode);
        string authorUserId = rez.String("authorUserId") ?? "";
        string authorName = rez.String("author") ?? "";
        double timePlayed = rez.Double("timePlayed") ?? 0;
        string status = rez.String("status") ?? "";

        int? localTeam = null;
        if (ulong.TryParse(authorUserId, out var authorId))
        {
            var me = players.FirstOrDefault(p => p.Id == authorId);
            if (me is not null)
                localTeam = me.Team;
        }

        return match with
        {
            TimePlayedSec = timePlayed,
            StatusRaw = status,
            AuthorName = authorName,
            AuthorUserId = authorUserId,
            LocalTeam = localTeam,
            Players = players,
            MyTeamBr = localTeam is int lt ? ComputeTeamBr(players, lt) : null,
            EnemyTeamBr = localTeam is int lt2 ? ComputeTeamBr(players, lt2 == 1 ? 2 : 1) : null,
            MyLineupBr = players.FirstOrDefault(p => ulong.TryParse(authorUserId, out var aid) && p.Id == aid)?.MaxBr,
        };
    }

    private static List<PlayerMatchInfo> ExtractPlayers(BlkBlock rez, BrDatabase brDb, string mode)
    {
        var players = new List<PlayerMatchInfo>();

        var playersInfo = rez.FindDescendant("playersInfo");
        if (playersInfo is not null)
        {
            foreach (var entry in playersInfo.Children)
            {
                var player = new PlayerMatchInfo
                {
                    Name = entry.String("name") is string n && n.Length > 0 ? n : entry.Name,
                    Id = (ulong)(entry.Long("id") ?? 0),
                    ClanTag = entry.String("clanTag") ?? "",
                    Team = (int)(entry.Long("team") ?? 0),
                    Country = (entry.String("country") ?? "").Replace("country_", ""),
                    Platform = entry.String("platform") ?? "",
                    WaitTimeSec = (entry.Double("wait_time") ?? 0) / 1000.0,
                    SquadId = entry.Long("squad") is > 0 ? (ulong)entry.Long("squad")!.Value : 0,
                    Mrank = entry.Long("mrank") is long mr and >= 0 ? (int)mr : null,
                };

                if (entry.Child("crafts") is { } crafts)
                {
                    foreach (var f in crafts.Fields.OrderBy(SlotOrder))
                    {
                        player.Crafts.Add(new CraftInfo
                        {
                            Name = f.Value.AsString,
                            Slot = SlotOrder(f),
                            Br = brDb.GetBr(f.Value.AsString, mode),
                        });
                    }
                }
                if (entry.Child("crafts_info") is { } craftsInfo)
                {
                    foreach (var c in craftsInfo.Children)
                    {
                        // Les blocs s'appellent array0, array1... : le véhicule est dans le champ "name".
                        var craftName = c.String("name") ?? c.Name;
                        var existing = player.Crafts.FirstOrDefault(x => x.Name == craftName);
                        if (existing is null)
                            continue;
                        existing.Type ??= c.String("type");
                        // Le rang du véhicule dans le replay (propre au mode joué et à la version du jeu)
                        // prime sur la base BR externe, qui peut être en retard après un patch.
                        if (c.Long("mrank") is long craftRank and >= 0)
                            existing.Br = PlayerMatchInfo.MrankToBr((int)craftRank);
                    }
                }
                players.Add(player);
            }
        }
        else if (rez.Child("matchingInfo") is { } matching && matching.Children.Count > 0)
        {
            // Ancien format : matchingInfo indexé par userId + blocs "player"
            var byId = new Dictionary<ulong, BlkBlock>();
            foreach (var p in rez.ChildrenNamed("player"))
            {
                if (ulong.TryParse(p.String("userId"), out var uid))
                    byId[uid] = p;
            }
            foreach (var entry in matching.Children)
            {
                if (!ulong.TryParse(entry.Name, out var uid))
                    continue;
                byId.TryGetValue(uid, out var resultPlayer);
                var player = new PlayerMatchInfo
                {
                    Name = resultPlayer?.String("name") ?? entry.Name,
                    Id = uid,
                    ClanTag = resultPlayer?.String("clanTag") ?? "",
                    Team = (int)(resultPlayer?.Long("team") ?? 0),
                };
                if (resultPlayer is not null)
                {
                    player.Kills = (int)(resultPlayer.Long("kills") ?? 0);
                    player.Deaths = (int)(resultPlayer.Long("deaths") ?? 0);
                    player.Assists = (int)(resultPlayer.Long("assists") ?? 0);
                    player.Score = (int)(resultPlayer.Long("score") ?? 0);
                }
                if (entry.Child("crafts_info") is { } ci)
                {
                    foreach (var c in ci.Children)
                    {
                        player.Crafts.Add(new CraftInfo
                        {
                            Name = c.String("name") ?? c.Name,
                            Type = c.String("type"),
                            Br = brDb.GetBr(c.String("name") ?? c.Name, mode),
                        });
                    }
                }
                players.Add(player);
            }
        }

        // Fusionne les statistiques de résultats (kills, score...) dans les joueurs playersInfo
        foreach (var p in rez.ChildrenNamed("player"))
        {
            if (!ulong.TryParse(p.String("userId"), out var uid))
                continue;
            var target = players.FirstOrDefault(x => x.Id == uid);
            if (target is null)
                continue;
            target.Kills = (int)(p.Long("kills") ?? 0);
            target.Deaths = (int)(p.Long("deaths") ?? 0);
            target.Assists = (int)(p.Long("assists") ?? 0);
            target.Score = (int)(p.Long("score") ?? 0);
        }

        return players;
    }

    private static int SlotOrder(BlkField f) =>
        int.TryParse(f.Name, out var slot) ? slot : int.MaxValue;

    public static TeamBrStats ComputeTeamBr(List<PlayerMatchInfo> players, int team)
    {
        var brs = players.Where(p => p.Team == team)
            .Select(p => p.MaxBr)
            .OfType<double>()
            .ToList();
        if (brs.Count == 0)
            return new TeamBrStats();
        return new TeamBrStats
        {
            AvgMaxBr = brs.Average(),
            MaxBr = brs.Max(),
            MinBr = brs.Min(),
            PlayersWithBr = brs.Count,
        };
    }

    public static string SessionKindName(uint sessionType) => sessionType switch
    {
        0x00 => "Bataille aléatoire",
        0x20 => "Bataille aléatoire",
        0x3C => "Bataille aérienne (simu)",
        0x1A => "Bataille navale",
        0x40 => "Bataille personnalisée",
        0x01 => "Mission utilisateur",
        _ => $"Session 0x{sessionType:X}",
    };

    public static string PrettifyMapName(string level)
    {
        if (string.IsNullOrEmpty(level))
            return "";
        var name = level;
        int slash = name.LastIndexOf('/');
        if (slash >= 0)
            name = name[(slash + 1)..];
        if (name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        if (name.StartsWith("avg_", StringComparison.Ordinal))
            name = name[4..];
        else if (name.StartsWith("air_", StringComparison.Ordinal))
            name = name[4..];
        var parts = name.Split('_');
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
                parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i][1..];
        }
        return string.Join(" ", parts);
    }
}
