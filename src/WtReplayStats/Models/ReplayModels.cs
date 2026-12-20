namespace WtReplayStats.Models;

/// <summary>Un véhicule de la ligne de formation d'un joueur, avec son Battle Rating.</summary>
public sealed class CraftInfo
{
    public required string Name { get; init; }
    public int Slot { get; init; }
    public string? Type { get; set; }
    public double? Br { get; set; }
}

/// <summary>Informations sur un joueur dans un match.</summary>
public sealed class PlayerMatchInfo
{
    public required string Name { get; set; }
    public ulong Id { get; set; }
    public string ClanTag { get; set; } = "";
    public int Team { get; set; }
    public string Country { get; set; } = "";
    public string Platform { get; set; } = "";
    public ulong SquadId { get; set; }
    public double WaitTimeSec { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public int Score { get; set; }
    public List<CraftInfo> Crafts { get; } = new();

    /// <summary>
    /// Rang économique (<c>mrank</c>) de la formation, tel qu'enregistré dans le replay.
    /// C'est la valeur utilisée par le matchmaking pour le mode joué ; elle vaut l'arrondi (moitié vers le haut)
    /// de la moyenne des deux meilleurs véhicules, et non le maximum.
    /// </summary>
    public int? Mrank { get; set; }

    /// <summary>BR de la formation déduit de <see cref="Mrank"/> (<c>mrank / 3 + 1</c>, arrondi à 0,1).</summary>
    public double? LineupBr => Mrank is int r ? MrankToBr(r) : null;

    /// <summary>BR le plus élevé parmi les véhicules (anciens replays sans <c>mrank</c> : valeur de repli).</summary>
    public double? CraftsMaxBr => Crafts.Count == 0 ? null : Crafts.Max(c => c.Br);

    /// <summary>
    /// BR de la formation utilisé pour les comparaisons : celui du matchmaking (<see cref="LineupBr"/>)
    /// quand le replay le fournit, sinon le BR maximal des véhicules (<see cref="CraftsMaxBr"/>).
    /// </summary>
    public double? MaxBr => LineupBr ?? CraftsMaxBr;

    /// <summary>Convertit un rang économique en Battle Rating (0 → 1.0, 10 → 4.3, 12 → 5.0).</summary>
    public static double MrankToBr(int mrank) => Math.Round(mrank / 3.0 + 1.0, 1);

    /// <summary>BR moyen de la ligne de formation.</summary>
    public double? AvgBr
    {
        get
        {
            var brs = Crafts.Where(c => c.Br.HasValue).Select(c => c.Br!.Value).ToList();
            return brs.Count == 0 ? null : brs.Average();
        }
    }
}

/// <summary>Statistiques BR agrégées pour une équipe.</summary>
public sealed class TeamBrStats
{
    public double? AvgMaxBr;
    public double? MaxBr;
    public double? MinBr;
    public int PlayersWithBr;
}

/// <summary>Un match (replay) analysé.</summary>
public sealed record ReplayMatch
{
    public required string FileName { get; init; }
    public long FileSizeBytes { get; init; }
    public bool IsServerReplay { get; init; }
    public string? ParseError { get; init; }

    public uint ReplayVersion { get; init; }
    public DateTime StartTimeUtc { get; init; }
    public string Level { get; init; } = "";
    public string MapName { get; init; } = "";
    public string MissionPath { get; init; } = "";
    public string BattleType { get; init; } = "";
    public string Mode { get; init; } = "";
    public string SessionKind { get; init; } = "";
    public string Environment { get; init; } = "";
    public string Visibility { get; init; } = "";
    public string BattleClass { get; init; } = "";
    public uint TimeLimitMin { get; init; }
    public uint ScoreLimit { get; init; }
    public double TimePlayedSec { get; init; }
    public string StatusRaw { get; init; } = "";
    public string AuthorName { get; init; } = "";
    public string AuthorUserId { get; init; } = "";
    public int? LocalTeam { get; init; }

    public bool TanksAllowed { get; init; }
    public bool PlanesAllowed { get; init; }
    public bool ShipsAllowed { get; init; }
    public bool HelicoptersAllowed { get; init; }

    public List<PlayerMatchInfo> Players { get; init; } = new();

    public string ResultLabel => StatusRaw switch
    {
        "success" => "Victoire",
        "fail" => "Défaite",
        "" => "—",
        _ => StatusRaw,
    };

    public TeamBrStats? MyTeamBr { get; init; }
    public TeamBrStats? EnemyTeamBr { get; init; }
    public double? MyLineupBr { get; init; }

    /// <summary>Différence de BR : moyenne des BR max ennemis - BR max de ma ligne.</summary>
    public double? BrDiffAvg => (EnemyTeamBr?.AvgMaxBr is double e && MyLineupBr is double m) ? e - m : null;

    /// <summary>Différence de BR : BR max ennemi - BR max de ma ligne.</summary>
    public double? BrDiffMax => (EnemyTeamBr?.MaxBr is double e && MyLineupBr is double m) ? e - m : null;

    public int Team1Count => Players.Count(p => p.Team == 1);
    public int Team2Count => Players.Count(p => p.Team == 2);
}
