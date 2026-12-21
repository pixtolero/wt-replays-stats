using WtReplayStats.Controls;
using WtReplayStats.Models;

namespace WtReplayStats.Stats;

/// <summary>Agrégats des statistiques personnelles calculés sur l'historique persistant.</summary>
public sealed class HistoryAggregate
{
    public int Total { get; set; }
    public int WithResult { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public double WinRate => WithResult > 0 ? (double)Wins / WithResult : 0;

    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public double? Kd => Deaths > 0 ? (double)Kills / Deaths : null;
    public double? AvgScore { get; set; }
    public double? AvgScorePerMin { get; set; }

    public int LongestWinStreak { get; set; }
    public int LongestLossStreak { get; set; }
    public int CurrentStreak { get; set; }

    public double? AvgMyBr { get; set; }
    public double? AvgEnemyBr { get; set; }
    public double? AvgBrDiff { get; set; }
    public double? AvgBrDiffMax { get; set; }
    public double? MaxBrDiffSeen { get; set; }
    public double? AvgWaitTimeSec { get; set; }
    public List<HistogramBin> BrDiffHistogram { get; set; } = new();
    public List<HistogramBin> EnemyBrHistogram { get; set; } = new();
    public List<DiffBucketStats> WinRateByDiff { get; set; } = new();

    public List<MapStats> Maps { get; set; } = new();
    public List<ModeStats> Modes { get; set; } = new();
    public List<HourStats> ByHour { get; set; } = new();
    public List<DayStats> ByDay { get; set; } = new();

    public int SquadMatches { get; set; }
    public int SquadWins { get; set; }
    public double? SquadWinRate => SquadMatches > 0 ? (double)SquadWins / SquadMatches : null;
    public int SoloMatches { get; set; }
    public int SoloWins { get; set; }
    public double? SoloWinRate => SoloMatches > 0 ? (double)SoloWins / SoloMatches : null;

    public double? AvgRank { get; set; }
    public double? AvgTopPercent { get; set; }
    public double? AvgEnemiesAbove { get; set; }
    public double? AvgKnownEnemies { get; set; }

    public List<GroupStats> Nations { get; set; } = new();
    public List<GroupStats> Classes { get; set; } = new();

    public List<TimeSeries>? KillDeathSeries { get; set; }

    /// <summary>Taux de victoire glissant en % (matchs avec résultat, du plus ancien au plus récent).</summary>
    public List<double> RollingWinRate { get; set; } = new();
    /// <summary>K/D glissant (kills / morts sur la fenêtre).</summary>
    public List<double> RollingKd { get; set; } = new();
    /// <summary>Écart de BR moyen glissant (ennemis moyens − mon BR).</summary>
    public List<double> RollingBrDiff { get; set; } = new();
    /// <summary>Mon BR (ligne de formation) par match, du plus ancien au plus récent.</summary>
    public List<double> MyBrSeries { get; set; } = new();
    /// <summary>BR moyen des équipes ennemies pour les mêmes matchs que <see cref="MyBrSeries"/>.</summary>
    public List<double> EnemyBrSeries { get; set; } = new();
    /// <summary>Nombre de matchs par jour calendaire local, un jour sans match valant 0.</summary>
    public List<double> DailyMatches { get; set; } = new();
    /// <summary>Premier jour (local) de <see cref="DailyMatches"/>.</summary>
    public DateTime? DailyFirstDay { get; set; }
    public DateTime? FirstMatch { get; set; }
    public DateTime? LastMatch { get; set; }
}

public static class HistoryStats
{
    /// <summary>Taille de la fenêtre des courbes glissantes, en matchs.</summary>
    public const int RollingWindow = 20;

    /// <summary>Nombre maximal de jours affichés dans le graphique d'activité.</summary>
    public const int DailyMaxDays = 60;

    /// <summary>
    /// Nombre de matchs par jour calendaire, du premier au dernier jour (jours vides inclus). Seuls les
    /// <paramref name="maxDays"/> derniers jours sont conservés ; <paramref name="firstDay"/> est le premier jour retourné.
    /// </summary>
    public static List<double> DailyCounts(IEnumerable<DateTime> days, int maxDays, out DateTime? firstDay)
    {
        var counts = days.GroupBy(d => d.Date).ToDictionary(g => g.Key, g => g.Count());
        firstDay = null;
        if (counts.Count == 0)
            return new List<double>();
        var last = counts.Keys.Max();
        var first = counts.Keys.Min();
        if ((last - first).TotalDays + 1 > maxDays)
            first = last.AddDays(-(maxDays - 1));
        firstDay = first;
        var result = new List<double>();
        for (var d = first; d <= last; d = d.AddDays(1))
            result.Add(counts.TryGetValue(d, out var c) ? c : 0);
        return result;
    }

    /// <summary>Nombre minimal de matchs dans la fenêtre avant de tracer un point.</summary>
    public const int RollingMinMatches = 5;

    /// <summary>
    /// Ratio glissant : pour chaque position, somme(num) / somme(den) sur les <paramref name="window"/> derniers
    /// éléments. Les positions avec moins de <paramref name="minCount"/> éléments, ou dont le dénominateur est nul,
    /// ne produisent aucun point.
    /// </summary>
    public static List<double> RollingRatio(IReadOnlyList<double> num, IReadOnlyList<double> den, int window, int minCount)
    {
        var result = new List<double>();
        double sn = 0, sd = 0;
        for (int i = 0; i < num.Count; i++)
        {
            sn += num[i];
            sd += den[i];
            if (i >= window)
            {
                sn -= num[i - window];
                sd -= den[i - window];
            }
            int count = Math.Min(i + 1, window);
            if (count >= minCount && sd > 1e-9)
                result.Add(sn / sd);
        }
        return result;
    }

    public static HistoryAggregate Compute(IEnumerable<HistoryEntry> entries)
    {
        var list = entries.ToList();
        var s = new HistoryAggregate { Total = list.Count };

        var withResult = list
            .Where(e => e.StatusRaw is "success" or "fail")
            .OrderBy(e => e.StartTimeUtcTicks)
            .ToList();
        s.WithResult = withResult.Count;
        s.Wins = withResult.Count(e => e.StatusRaw == "success");
        s.Losses = withResult.Count(e => e.StatusRaw == "fail");

        s.Kills = list.Sum(e => e.Kills);
        s.Deaths = list.Sum(e => e.Deaths);
        s.Assists = list.Sum(e => e.Assists);
        if (list.Count > 0)
            s.AvgScore = list.Average(e => (double)e.Score);

        var spm = list.Where(e => e.TimePlayedSec > 0)
            .Select(e => e.Score * 60.0 / e.TimePlayedSec)
            .ToList();
        if (spm.Count > 0)
            s.AvgScorePerMin = spm.Average();

        int cw = 0, lw = 0, cl = 0, ll = 0;
        foreach (var e in withResult)
        {
            if (e.StatusRaw == "success")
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

        var withBr = list.Where(e => e.BrDiffAvg.HasValue).ToList();
        if (withBr.Count > 0)
            s.AvgBrDiff = withBr.Average(e => e.BrDiffAvg!.Value);
        var diffsMax = list.Where(e => e.BrDiffMax.HasValue).Select(e => e.BrDiffMax!.Value).ToList();
        if (diffsMax.Count > 0)
        {
            s.AvgBrDiffMax = diffsMax.Average();
            s.MaxBrDiffSeen = diffsMax.Max();
        }
        var myBrs = list.Where(e => e.MyBr.HasValue).Select(e => e.MyBr!.Value).ToList();
        if (myBrs.Count > 0)
            s.AvgMyBr = myBrs.Average();
        var enemyBrs = list.Where(e => e.EnemyBrAvg.HasValue).Select(e => e.EnemyBrAvg!.Value).ToList();
        if (enemyBrs.Count > 0)
            s.AvgEnemyBr = enemyBrs.Average();

        var waits = list.Where(e => e.WaitTimeSec > 0).Select(e => e.WaitTimeSec).ToList();
        if (waits.Count > 0)
            s.AvgWaitTimeSec = waits.Average();

        s.BrDiffHistogram = StatsEngine.BuildHistogram(
            withBr.Select(e => e.BrDiffAvg!.Value), 0.3, -3.0, 3.0);
        s.EnemyBrHistogram = StatsEngine.BuildHistogram(enemyBrs, 1.0, 1.0, 15.0);
        s.WinRateByDiff = StatsEngine.BuildDiffBuckets(
            withResult.Where(e => e.BrDiffAvg.HasValue)
                .Select(e => (e.BrDiffAvg!.Value, e.StatusRaw == "success", e.Kills, e.Deaths)));

        s.Maps = list
            .GroupBy(e => string.IsNullOrEmpty(e.MapName) ? "?" : e.MapName)
            .Select(g => new MapStats
            {
                Map = g.Key,
                Matches = g.Count(),
                Wins = g.Count(e => e.StatusRaw == "success"),
                Kills = g.Sum(e => e.Kills),
                Deaths = g.Sum(e => e.Deaths),
                AvgBrDiff = g.Any(e => e.BrDiffAvg.HasValue)
                    ? g.Where(e => e.BrDiffAvg.HasValue).Average(e => e.BrDiffAvg!.Value)
                    : null,
            })
            .OrderByDescending(x => x.Matches)
            .ToList();

        s.Modes = list
            .GroupBy(e => string.IsNullOrEmpty(e.Mode) ? "?" : e.Mode)
            .Select(g => new ModeStats
            {
                Mode = g.Key,
                Matches = g.Count(),
                Wins = g.Count(e => e.StatusRaw == "success"),
                AvgBrDiff = g.Any(e => e.BrDiffAvg.HasValue)
                    ? g.Where(e => e.BrDiffAvg.HasValue).Average(e => e.BrDiffAvg!.Value)
                    : null,
            })
            .OrderByDescending(x => x.Matches)
            .ToList();

        var resultTimes = withResult
            .Where(e => e.StartTimeUtcTicks != 0)
            .Select(e => (Local: e.StartTimeUtc.ToLocalTime(), Win: e.StatusRaw == "success"))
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

        s.SquadMatches = list.Count(e => e.InSquad);
        s.SquadWins = list.Count(e => e.InSquad && e.StatusRaw == "success");
        s.SoloMatches = list.Count(e => !e.InSquad && e.StatusRaw is "success" or "fail");
        s.SoloWins = list.Count(e => !e.InSquad && e.StatusRaw == "success");

        var ranks = list.Where(e => e.Rank is > 0 && e.TeamSize is > 1).ToList();
        if (ranks.Count > 0)
        {
            s.AvgRank = ranks.Average(e => (double)e.Rank!.Value);
            s.AvgTopPercent = ranks.Average(e => (double)e.Rank!.Value / e.TeamSize!.Value);
        }

        var ups = list.Where(e => e.KnownEnemies > 0).ToList();
        if (ups.Count > 0)
        {
            s.AvgEnemiesAbove = ups.Average(e => (double)e.EnemiesAbove);
            s.AvgKnownEnemies = ups.Average(e => (double)e.KnownEnemies);
        }

        var nations = new Dictionary<string, GroupStats>(StringComparer.OrdinalIgnoreCase);
        var classes = new Dictionary<string, GroupStats>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in list)
        {
            var eNations = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { StatsEngine.PrettifyCountry(e.Nation) };
            var eClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in e.Crafts)
                eClasses.Add(StatsEngine.PrettifyCraftType(c.Type));
            foreach (var n in eNations)
                StatsEngine.AddGroup(nations, n, e.Kills, e.Deaths);
            foreach (var cls in eClasses)
                StatsEngine.AddGroup(classes, cls, e.Kills, e.Deaths);
        }
        s.Nations = nations.Values.OrderByDescending(g => g.Matches).ThenBy(g => g.Name).ToList();
        s.Classes = classes.Values.OrderByDescending(g => g.Matches).ThenBy(g => g.Name).ToList();

        s.RollingWinRate = RollingRatio(
            withResult.Select(e => e.StatusRaw == "success" ? 100.0 : 0.0).ToList(),
            withResult.Select(_ => 1.0).ToList(), RollingWindow, RollingMinMatches);
        var byTime = list.OrderBy(e => e.StartTimeUtcTicks).ToList();
        s.RollingKd = RollingRatio(
            byTime.Select(e => (double)e.Kills).ToList(),
            byTime.Select(e => (double)e.Deaths).ToList(), RollingWindow, RollingMinMatches);
        var withDiff = byTime.Where(e => e.BrDiffAvg.HasValue).ToList();
        s.RollingBrDiff = RollingRatio(
            withDiff.Select(e => e.BrDiffAvg!.Value).ToList(),
            withDiff.Select(_ => 1.0).ToList(), RollingWindow, RollingMinMatches);

        var withBoth = byTime.Where(e => e.MyBr.HasValue && e.EnemyBrAvg.HasValue).ToList();
        s.MyBrSeries = withBoth.Select(e => e.MyBr!.Value).ToList();
        s.EnemyBrSeries = withBoth.Select(e => e.EnemyBrAvg!.Value).ToList();
        s.DailyMatches = DailyCounts(
            byTime.Where(e => e.StartTimeUtcTicks != 0).Select(e => e.StartTimeUtc.ToLocalTime()),
            DailyMaxDays, out var dailyFirst);
        s.DailyFirstDay = dailyFirst;

        var timeline = list.Where(e => e.StartTimeUtcTicks != 0).OrderBy(e => e.StartTimeUtcTicks).ToList();
        if (timeline.Count > 0)
        {
            int ck = 0, cd = 0;
            var kills = new List<double>(timeline.Count);
            var deaths = new List<double>(timeline.Count);
            foreach (var e in timeline)
            {
                ck += e.Kills;
                cd += e.Deaths;
                kills.Add(ck);
                deaths.Add(cd);
            }
            s.KillDeathSeries = new List<TimeSeries>
            {
                new() { Label = "Kills cumulés", Color = System.Windows.Media.Color.FromRgb(0x1E, 0x8E, 0x3E), Values = kills },
                new() { Label = "Morts cumulées", Color = System.Windows.Media.Color.FromRgb(0xD9, 0x30, 0x25), Values = deaths },
            };
            s.FirstMatch = timeline[0].StartTimeUtc;
            s.LastMatch = timeline[^1].StartTimeUtc;
        }

        return s;
    }
}
