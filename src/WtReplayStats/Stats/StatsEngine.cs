using System.Globalization;
using WtReplayStats.Controls;
using WtReplayStats.Models;
using WtReplayStats.Parsing;

namespace WtReplayStats.Stats;

public sealed class HistogramBin
{
    public double Min { get; init; }
    public double Max { get; init; }
    public int Count { get; set; }
    public string Label { get; init; } = "";
}

public sealed class MapStats
{
    public string Map { get; init; } = "";
    public int Matches { get; set; }
    public int Wins { get; set; }
    public double WinRate => Matches > 0 ? (double)Wins / Matches : 0;
    public double? AvgBrDiff { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public double? Kd => Deaths > 0 ? (double)Kills / Deaths : (Kills > 0 ? Kills : null);
}

public sealed class ModeStats
{
    public string Mode { get; init; } = "";
    public int Matches { get; set; }
    public int Wins { get; set; }
    public double? AvgBrDiff { get; set; }
}

public sealed class DiffBucketStats
{
    public string Label { get; init; } = "";
    public double MidDiff { get; init; }
    public int Matches { get; set; }
    public int Wins { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public double WinRate => Matches > 0 ? (double)Wins / Matches : 0;
    public double? Kd => Kills + Deaths > 0 ? (double)Kills / Deaths : (Kills > 0 ? Kills : null);
}

public sealed class HourStats
{
    public int Hour { get; init; }
    public int Matches { get; set; }
    public int Wins { get; set; }
    public double WinRate => Matches > 0 ? (double)Wins / Matches : 0;
}

public sealed class DayStats
{
    public DayOfWeek Day { get; init; }
    public int Matches { get; set; }
    public int Wins { get; set; }
    public double WinRate => Matches > 0 ? (double)Wins / Matches : 0;
}

public sealed class PlayerStats
{
    public string Name { get; init; } = "";
    public string ClanTag { get; init; } = "";
    public int Matches { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public double AvgScore { get; set; }
    public double? Kd => Deaths > 0 ? (double)Kills / Deaths : (Kills > 0 ? Kills : null);
}

public sealed class VehicleStats
{
    public string Vehicle { get; init; } = "";
    public int Matches { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public double AvgScore { get; set; }
    public double? Kd => Deaths > 0 ? (double)Kills / Deaths : (Kills > 0 ? Kills : null);
}

public sealed class GroupStats
{
    public string Name { get; init; } = "";
    public int Matches { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public double? Kd => Deaths > 0 ? (double)Kills / Deaths : (Kills > 0 ? Kills : null);
}

public sealed class AggregateStats
{
    public int TotalFiles { get; set; }
    public int ParseErrors { get; set; }
    public int ServerReplays { get; set; }
    public int AnalysedMatches { get; set; }
    public int MatchesWithBr { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public double WinRate => Wins + Losses > 0 ? (double)Wins / (Wins + Losses) : 0;
    public double? AvgBrDiff { get; set; }
    public double? AvgBrDiffMax { get; set; }
    public double? AvgEnemyBr { get; set; }
    public double? AvgMyBr { get; set; }
    public double? AvgEnemyTeamSize { get; set; }
    public double? AvgWaitTimeSec { get; set; }
    public double? MaxBrDiffSeen { get; set; }
    public DateTime? FirstMatch { get; set; }
    public DateTime? LastMatch { get; set; }
    public List<HistogramBin> BrDiffHistogram { get; set; } = new();
    public List<HistogramBin> MyBrHistogram { get; set; } = new();
    public List<HistogramBin> EnemyBrHistogram { get; set; } = new();
    public List<HistogramBin> TeamSizeHistogram { get; set; } = new();
    public List<MapStats> Maps { get; set; } = new();
    public List<ModeStats> Modes { get; set; } = new();
    public List<DiffBucketStats> WinRateByDiff { get; set; } = new();
    public List<string> UnknownVehicles { get; set; } = new();
    public int UnknownCraftCount { get; set; }

    public int AuthorMatches { get; set; }
    public int AuthorKills { get; set; }
    public int AuthorDeaths { get; set; }
    public int AuthorAssists { get; set; }
    public double AuthorAvgScore { get; set; }
    public double? AuthorKd => AuthorDeaths > 0
        ? (double)AuthorKills / AuthorDeaths
        : (AuthorKills > 0 ? AuthorKills : null);

    public List<PlayerStats> TopPlayers { get; set; } = new();
    public List<VehicleStats> Vehicles { get; set; } = new();
    public List<TimeSeries>? KillDeathSeries { get; set; }
    public DateTime? TimelineFirst { get; set; }
    public DateTime? TimelineLast { get; set; }

    public int SquadMatches { get; set; }
    public int SquadWins { get; set; }
    public double? SquadWinRate => SquadMatches > 0 ? (double)SquadWins / SquadMatches : null;
    public int SoloMatches { get; set; }
    public int SoloWins { get; set; }
    public double? SoloWinRate => SoloMatches > 0 ? (double)SoloWins / SoloMatches : null;

    public double? AvgTeamImbalance { get; set; }
    public double? MaxTeamImbalance { get; set; }
    public int UnbalancedMatches { get; set; }
    public List<HistogramBin> TeamImbalanceHistogram { get; set; } = new();

    public double? AvgAuthorRank { get; set; }
    public double? AvgAuthorTopPercent { get; set; }
    public List<HourStats> ByHour { get; set; } = new();
    public List<DayStats> ByDay { get; set; } = new();

    public int LongestWinStreak { get; set; }
    public int LongestLossStreak { get; set; }
    public int CurrentStreak { get; set; }
    public double? AvgAuthorScorePerMin { get; set; }
    public List<GroupStats> MyNations { get; set; } = new();
    public List<GroupStats> MyClasses { get; set; } = new();
    public double? AvgEnemiesAboveMyBr { get; set; }
    public double? AvgKnownEnemies { get; set; }
}

public static class StatsEngine
{
    public static AggregateStats Compute(IEnumerable<ReplayMatch> matches)
    {
        var list = matches.ToList();
        var s = new AggregateStats
        {
            TotalFiles = list.Count,
            ParseErrors = list.Count(m => m.ParseError is not null),
            ServerReplays = list.Count(m => m.IsServerReplay),
        };

        var analysed = list.Where(m => !m.IsServerReplay && m.ParseError is null).ToList();
        s.AnalysedMatches = analysed.Count;

        var withResult = analysed.Where(m => m.StatusRaw is "success" or "fail").ToList();
        s.Wins = withResult.Count(m => m.StatusRaw == "success");
        s.Losses = withResult.Count(m => m.StatusRaw == "fail");

        var withBr = analysed.Where(m => m.BrDiffAvg.HasValue).ToList();
        s.MatchesWithBr = withBr.Count;
        if (withBr.Count > 0)
            s.AvgBrDiff = withBr.Average(m => m.BrDiffAvg!.Value);

        var diffsMax = withBr.Where(m => m.BrDiffMax.HasValue).Select(m => m.BrDiffMax!.Value).ToList();
        if (diffsMax.Count > 0)
        {
            s.AvgBrDiffMax = diffsMax.Average();
            s.MaxBrDiffSeen = diffsMax.Max();
        }

        var enemyBr = analysed.Where(m => m.EnemyTeamBr?.AvgMaxBr is not null).ToList();
        if (enemyBr.Count > 0)
            s.AvgEnemyBr = enemyBr.Average(m => m.EnemyTeamBr!.AvgMaxBr!.Value);

        var myBr = analysed.Where(m => m.MyLineupBr is not null).ToList();
        if (myBr.Count > 0)
            s.AvgMyBr = myBr.Average(m => m.MyLineupBr!.Value);

        var teamSizes = analysed.Where(m => m.EnemyTeamBr is not null)
            .Select(m => (double?)Math.Max(m.Team1Count, m.Team2Count))
            .ToList();
        if (teamSizes.Count > 0)
            s.AvgEnemyTeamSize = teamSizes.Average();

        var waits = analysed.SelectMany(m => m.Players)
            .Where(p => p.WaitTimeSec > 0)
            .Select(p => p.WaitTimeSec)
            .ToList();
        if (waits.Count > 0)
            s.AvgWaitTimeSec = waits.Average();

        var dates = analysed.Select(m => m.StartTimeUtc).OrderBy(d => d).ToList();
        if (dates.Count > 0)
        {
            s.FirstMatch = dates.First();
            s.LastMatch = dates.Last();
        }

        s.BrDiffHistogram = BuildHistogram(
            withBr.Select(m => m.BrDiffAvg!.Value), 0.3, -3.0, 3.0);
        s.MyBrHistogram = BuildHistogram(
            analysed.Where(m => m.MyLineupBr.HasValue).Select(m => m.MyLineupBr!.Value), 1.0, 1.0, 15.0);
        s.EnemyBrHistogram = BuildHistogram(
            enemyBr.Select(m => m.EnemyTeamBr!.AvgMaxBr!.Value), 1.0, 1.0, 15.0);
        s.TeamSizeHistogram = BuildHistogram(
            analysed.Select(m => (double)Math.Max(m.Team1Count, m.Team2Count)), 1.0, 0, 16);

        s.Maps = analysed
            .GroupBy(m => string.IsNullOrEmpty(m.MapName) ? "?" : m.MapName)
            .Select(g => new MapStats
            {
                Map = g.Key,
                Matches = g.Count(),
                Wins = g.Count(m => m.StatusRaw == "success"),
                AvgBrDiff = SafeAvg(g.Where(m => m.BrDiffAvg.HasValue).Select(m => m.BrDiffAvg!.Value)),
                Kills = g.Sum(m => m.Players.Sum(p => p.Kills)),
                Deaths = g.Sum(m => m.Players.Sum(p => p.Deaths)),
            })
            .OrderByDescending(x => x.Matches)
            .ToList();

        s.Modes = analysed
            .GroupBy(m => string.IsNullOrEmpty(m.Mode) ? "?" : m.Mode)
            .Select(g => new ModeStats
            {
                Mode = g.Key,
                Matches = g.Count(),
                Wins = g.Count(m => m.StatusRaw == "success"),
                AvgBrDiff = SafeAvg(g.Where(m => m.BrDiffAvg.HasValue).Select(m => m.BrDiffAvg!.Value)),
            })
            .OrderByDescending(x => x.Matches)
            .ToList();

        s.WinRateByDiff = BuildDiffBuckets(
            withResult.Where(m => m.BrDiffAvg.HasValue).Select(m =>
            {
                var a = FindAuthor(m);
                return (m.BrDiffAvg!.Value, m.StatusRaw == "success", a?.Kills ?? 0, a?.Deaths ?? 0);
            }));

        var unknownCrafts = analysed.SelectMany(m => m.Players)
            .SelectMany(p => p.Crafts)
            .Where(c => !c.Br.HasValue)
            .ToList();
        s.UnknownCraftCount = unknownCrafts.Count;
        s.UnknownVehicles = unknownCrafts
            .Select(c => c.Name)
            .Distinct()
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var authorMatches = analysed
            .Select(m => (m, Me: FindAuthor(m)))
            .Where(t => t.Me is not null)
            .ToList();
        s.AuthorMatches = authorMatches.Count;
        s.AuthorKills = authorMatches.Sum(t => t.Me!.Kills);
        s.AuthorDeaths = authorMatches.Sum(t => t.Me!.Deaths);
        s.AuthorAssists = authorMatches.Sum(t => t.Me!.Assists);
        if (authorMatches.Count > 0)
            s.AuthorAvgScore = authorMatches.Average(t => (double)t.Me!.Score);

        var scorePerMin = authorMatches
            .Where(t => t.m.TimePlayedSec > 0)
            .Select(t => t.Me!.Score * 60.0 / t.m.TimePlayedSec)
            .ToList();
        if (scorePerMin.Count > 0)
            s.AvgAuthorScorePerMin = scorePerMin.Average();

        var nations = new Dictionary<string, GroupStats>(StringComparer.OrdinalIgnoreCase);
        var classes = new Dictionary<string, GroupStats>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, me) in authorMatches)
        {
            var meNations = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { PrettifyCountry(me!.Country) };
            var meClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in me.Crafts)
                meClasses.Add(PrettifyCraftType(c.Type));
            foreach (var n in meNations)
                AddGroup(nations, n, me.Kills, me.Deaths);
            foreach (var cls in meClasses)
                AddGroup(classes, cls, me.Kills, me.Deaths);
        }
        s.MyNations = nations.Values.OrderByDescending(g => g.Matches).ThenBy(g => g.Name).ToList();
        s.MyClasses = classes.Values.OrderByDescending(g => g.Matches).ThenBy(g => g.Name).ToList();

        var ranks = new List<int>();
        var topPercents = new List<double>();
        foreach (var m in analysed)
        {
            var me = FindAuthor(m);
            if (me is null)
                continue;
            var team = m.Players.Where(p => p.Team == me.Team).ToList();
            if (team.Count < 2)
                continue;
            int rank = team.OrderByDescending(p => p.Score).ToList().FindIndex(p => p.Id == me.Id) + 1;
            if (rank <= 0)
                continue;
            ranks.Add(rank);
            topPercents.Add((double)rank / team.Count);
        }
        if (ranks.Count > 0)
        {
            s.AvgAuthorRank = ranks.Average();
            s.AvgAuthorTopPercent = topPercents.Average();
        }

        var resultTimes = withResult
            .Where(m => m.StartTimeUtc != default)
            .Select(m => (Local: m.StartTimeUtc.ToLocalTime(), Win: m.StatusRaw == "success"))
            .ToList();
        s.ByHour = resultTimes
            .GroupBy(t => t.Local.Hour)
            .Select(g => new HourStats { Hour = g.Key, Matches = g.Count(), Wins = g.Count(t => t.Win) })
            .OrderBy(x => x.Hour)
            .ToList();
        s.ByDay = resultTimes
            .GroupBy(t => t.Local.DayOfWeek)
            .Select(g => new DayStats { Day = g.Key, Matches = g.Count(), Wins = g.Count(t => t.Win) })
            .OrderBy(x => ((int)x.Day + 6) % 7)
            .ToList();

        s.TopPlayers = analysed.SelectMany(m => m.Players)
            .GroupBy(p => p.Id != 0 ? "id:" + p.Id : "name:" + p.Name)
            .Select(g => new PlayerStats
            {
                Name = g.First().Name,
                ClanTag = g.First().ClanTag,
                Matches = g.Count(),
                Kills = g.Sum(p => p.Kills),
                Deaths = g.Sum(p => p.Deaths),
                Assists = g.Sum(p => p.Assists),
                AvgScore = g.Average(p => (double)p.Score),
            })
            .OrderByDescending(p => p.Kills)
            .ToList();

        s.Vehicles = analysed.SelectMany(m => m.Players.SelectMany(p => p.Crafts.Select(c => (Player: p, Craft: c))))
            .GroupBy(t => t.Craft.Name)
            .Select(g => new VehicleStats
            {
                Vehicle = g.Key,
                Matches = g.Count(),
                Kills = g.Sum(t => t.Player.Kills),
                Deaths = g.Sum(t => t.Player.Deaths),
                AvgScore = g.Average(t => (double)t.Player.Score),
            })
            .OrderByDescending(v => v.Matches)
            .ThenBy(v => v.Vehicle, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var timeline = analysed
            .Where(m => m.StartTimeUtc != default)
            .Select(m => (m.StartTimeUtc, Me: FindAuthor(m)))
            .Where(t => t.Me is not null)
            .OrderBy(t => t.StartTimeUtc)
            .ToList();
        if (timeline.Count > 0)
        {
            int ck = 0, cd = 0;
            var kills = new List<double>(timeline.Count);
            var deaths = new List<double>(timeline.Count);
            foreach (var t in timeline)
            {
                ck += t.Me!.Kills;
                cd += t.Me!.Deaths;
                kills.Add(ck);
                deaths.Add(cd);
            }
            s.KillDeathSeries = new List<TimeSeries>
            {
                new() { Label = "Kills cumulés", Color = System.Windows.Media.Color.FromRgb(0x1E, 0x8E, 0x3E), Values = kills },
                new() { Label = "Morts cumulées", Color = System.Windows.Media.Color.FromRgb(0xD9, 0x30, 0x25), Values = deaths },
            };
            s.TimelineFirst = timeline[0].StartTimeUtc;
            s.TimelineLast = timeline[^1].StartTimeUtc;
        }

        int squadMatches = 0, squadWins = 0, soloMatches = 0, soloWins = 0;
        foreach (var m in analysed)
        {
            var me = FindAuthor(m);
            if (me is null)
                continue;
            bool win = m.StatusRaw == "success";
            bool hasResult = m.StatusRaw is "success" or "fail";
            int squadSize = me.SquadId != 0
                ? m.Players.Count(p => p.Team == me.Team && p.SquadId == me.SquadId)
                : 0;
            if (squadSize >= 2)
            {
                squadMatches++;
                if (win)
                    squadWins++;
            }
            else if (hasResult)
            {
                soloMatches++;
                if (win)
                    soloWins++;
            }
        }
        s.SquadMatches = squadMatches;
        s.SquadWins = squadWins;
        s.SoloMatches = soloMatches;
        s.SoloWins = soloWins;

        var imbalances = analysed
            .Select(m => (T1: ReplayParser.ComputeTeamBr(m.Players, 1), T2: ReplayParser.ComputeTeamBr(m.Players, 2)))
            .Where(t => t.T1.AvgMaxBr is double a && t.T2.AvgMaxBr is double b)
            .Select(t => t.T1.AvgMaxBr!.Value - t.T2.AvgMaxBr!.Value)
            .ToList();
        if (imbalances.Count > 0)
        {
            s.AvgTeamImbalance = imbalances.Average(Math.Abs);
            s.MaxTeamImbalance = imbalances.Max(Math.Abs);
            s.UnbalancedMatches = imbalances.Count(d => Math.Abs(d) >= 1.0);
        }
        s.TeamImbalanceHistogram = BuildHistogram(imbalances, 0.3, -3.0, 3.0);

        var results = withResult
            .OrderBy(m => m.StartTimeUtc)
            .Select(m => m.StatusRaw == "success")
            .ToList();
        int cw = 0, lw = 0, cl = 0, ll = 0;
        foreach (var win in results)
        {
            if (win)
            {
                cw++;
                cl = 0;
                if (cw > lw) lw = cw;
            }
            else
            {
                cl++;
                cw = 0;
                if (cl > ll) ll = cl;
            }
        }
        s.LongestWinStreak = lw;
        s.LongestLossStreak = ll;
        s.CurrentStreak = cw > 0 ? cw : -cl;

        var upCounts = new List<(int Above, int Known)>();
        foreach (var m in analysed)
        {
            if (m.MyLineupBr is not double my || m.LocalTeam is not int lt)
                continue;
            upCounts.Add((
                m.Players.Count(p => p.Team != lt && p.MaxBr is double b && b > my + 0.05),
                m.Players.Count(p => p.Team != lt && p.MaxBr.HasValue)));
        }
        if (upCounts.Count > 0)
        {
            s.AvgEnemiesAboveMyBr = upCounts.Average(x => (double)x.Above);
            s.AvgKnownEnemies = upCounts.Average(x => (double)x.Known);
        }

        return s;
    }

    public static PlayerMatchInfo? FindAuthor(ReplayMatch m) =>
        m.Players.FirstOrDefault(p => p.Id.ToString(CultureInfo.InvariantCulture) == m.AuthorUserId);

    /// <summary>Rang de l'auteur (1 = meilleur score) dans son équipe, et taille de l'équipe.</summary>
    public static (int Rank, int Size)? AuthorRank(ReplayMatch m)
    {
        var me = FindAuthor(m);
        if (me is null)
            return null;
        var team = m.Players.Where(p => p.Team == me.Team).ToList();
        if (team.Count < 2)
            return null;
        int rank = team.OrderByDescending(p => p.Score).ToList().FindIndex(p => p.Id == me.Id) + 1;
        return rank > 0 ? (rank, team.Count) : null;
    }

    public static void AddGroup(Dictionary<string, GroupStats> groups, string name, int kills, int deaths)
    {
        if (!groups.TryGetValue(name, out var g))
        {
            g = new GroupStats { Name = name };
            groups[name] = g;
        }
        g.Matches++;
        g.Kills += kills;
        g.Deaths += deaths;
    }

    public static string PrettifyCountry(string? country) => country?.ToLowerInvariant() switch
    {
        "ussr" => "URSS",
        "germ" => "Allemagne",
        "us" => "USA",
        "uk" => "Royaume-Uni",
        "fr" => "France",
        "jp" => "Japon",
        "it" => "Italie",
        "cn" => "Chine",
        "sw" => "Suède",
        "il" => "Israël",
        null or "" => "?",
        _ => country,
    };

    public static string PrettifyCraftType(string? type) => type?.ToLowerInvariant() switch
    {
        "tank" or "tanks" => "Chars",
        "plane" or "aircraft" or "planes" => "Avions",
        "helicopter" or "helicopters" => "Hélicos",
        "ship" or "ships" or "boat" or "torpedo_boat" or "gunboat" or "destroyer"
            or "cruiser" or "battleship" or "submarine" => "Navires",
        null or "" => "?",
        _ => type,
    };

    public static List<DiffBucketStats> BuildDiffBuckets(
        IEnumerable<(double Diff, bool Win, int Kills, int Deaths)> matches)
    {
        var defs = new (string Label, double Mid, Func<double, bool> In)[]
        {
            ("≤ −1.0 (gros downtier)", -1.5, d => d <= -1.0),
            ("−1.0 à −0.5", -0.75, d => d > -1.0 && d <= -0.5),
            ("−0.5 à −0.15", -0.3, d => d > -0.5 && d <= -0.15),
            ("±0.15 (équilibré)", 0.0, d => d > -0.15 && d < 0.15),
            ("+0.15 à +0.5", 0.3, d => d >= 0.15 && d < 0.5),
            ("+0.5 à +1.0", 0.75, d => d >= 0.5 && d < 1.0),
            ("≥ +1.0 (gros uptier)", 1.5, d => d >= 1.0),
        };
        var list = defs.Select(d => new DiffBucketStats { Label = d.Label, MidDiff = d.Mid }).ToList();
        foreach (var (diff, win, kills, deaths) in matches)
        {
            for (int i = 0; i < defs.Length; i++)
            {
                if (!defs[i].In(diff))
                    continue;
                list[i].Matches++;
                if (win)
                    list[i].Wins++;
                list[i].Kills += kills;
                list[i].Deaths += deaths;
                break;
            }
        }
        return list;
    }

    private static double? SafeAvg(IEnumerable<double> values)
    {
        var list = values.ToList();
        return list.Count == 0 ? null : list.Average();
    }

    public static List<HistogramBin> BuildHistogram(IEnumerable<double> values, double step, double min, double max)
    {
        var bins = new List<HistogramBin>();
        if (step <= 0)
            return bins;
        for (double lo = min; lo < max; lo += step)
        {
            double hi = Math.Min(lo + step, max);
            bins.Add(new HistogramBin
            {
                Min = lo,
                Max = hi,
                Label = step < 1 ? FormatBr(lo) : FormatBr(lo),
            });
        }
        foreach (var v in values)
        {
            int idx = (int)Math.Floor((v - min) / step);
            if (idx >= 0 && idx < bins.Count)
                bins[idx].Count++;
        }
        return bins;
    }

    private static string FormatBr(double v)
    {
        var rounded = Math.Round(v * 10) / 10;
        if (rounded == 0)
            rounded = 0; // évite l'affichage « -0.0 »
        return rounded.ToString("0.0", System.Globalization.CultureInfo.CurrentCulture);
    }
}
