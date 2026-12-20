namespace WtReplayStats.Models;

/// <summary>Un véhicule de la ligne de formation du joueur local, tel que stocké dans l'historique.</summary>
public sealed class HistoryCraft
{
    public string Name { get; set; } = "";
    public string? Type { get; set; }
    public double? Br { get; set; }
}

/// <summary>
/// Un match tel que conservé dans l'historique persistant : statistiques du
/// joueur local uniquement (les matchs où le joueur local n'est pas identifié
/// ne sont pas conservés).
/// </summary>
public sealed class HistoryEntry
{
    public string FileName { get; set; } = "";
    public long FileSizeBytes { get; set; }
    public long StartTimeUtcTicks { get; set; }
    public string MapName { get; set; } = "";
    public string Mode { get; set; } = "";
    public string SessionKind { get; set; } = "";
    public string StatusRaw { get; set; } = "";
    public string Nation { get; set; } = "";

    /// <summary>
    /// Méthode de calcul des BR de cette entrée : 0 = BR maximal des véhicules (base externe, anciennes versions),
    /// 1 = rang de formation (<c>mrank</c>) du replay. Une entrée de méthode inférieure est remplacée quand le même
    /// match est ré-analysé avec une méthode plus récente.
    /// </summary>
    public int BrMethod { get; set; }

    public double? MyBr { get; set; }
    public double? EnemyBrAvg { get; set; }
    public double? BrDiffAvg { get; set; }
    public double? BrDiffMax { get; set; }

    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public int Score { get; set; }
    public double TimePlayedSec { get; set; }
    public double WaitTimeSec { get; set; }

    public bool InSquad { get; set; }
    public int? Rank { get; set; }
    public int? TeamSize { get; set; }
    public int EnemiesAbove { get; set; }
    public int KnownEnemies { get; set; }

    public List<HistoryCraft> Crafts { get; set; } = new();

    public DateTime StartTimeUtc => new(StartTimeUtcTicks, DateTimeKind.Utc);
}
