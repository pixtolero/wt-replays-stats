using WtReplayStats.Models;

namespace WtReplayStats.Stats;

/// <summary>Convertit un match analysé en entrée d'historique (joueur local uniquement).</summary>
public static class HistoryMapper
{
    public static HistoryEntry? FromMatch(ReplayMatch m)
    {
        var me = StatsEngine.FindAuthor(m);
        if (me is null)
            return null;

        int above = 0, known = 0;
        if (m.MyLineupBr is double my && m.LocalTeam is int lt)
        {
            above = m.Players.Count(p => p.Team != lt && p.MaxBr is double b && b > my + 0.05);
            known = m.Players.Count(p => p.Team != lt && p.MaxBr.HasValue);
        }

        bool inSquad = me.SquadId != 0
            && m.Players.Count(p => p.Team == me.Team && p.SquadId == me.SquadId) >= 2;
        var rank = StatsEngine.AuthorRank(m);

        return new HistoryEntry
        {
            FileName = m.FileName,
            FileSizeBytes = m.FileSizeBytes,
            StartTimeUtcTicks = m.StartTimeUtc.Ticks,
            MapName = m.MapName,
            Mode = m.Mode,
            SessionKind = m.SessionKind,
            StatusRaw = m.StatusRaw,
            Nation = me.Country,
            BrMethod = me.Mrank.HasValue ? 1 : 0,
            MyBr = m.MyLineupBr,
            EnemyBrAvg = m.EnemyTeamBr?.AvgMaxBr,
            BrDiffAvg = m.BrDiffAvg,
            BrDiffMax = m.BrDiffMax,
            Kills = me.Kills,
            Deaths = me.Deaths,
            Assists = me.Assists,
            Score = me.Score,
            TimePlayedSec = m.TimePlayedSec,
            WaitTimeSec = me.WaitTimeSec,
            InSquad = inSquad,
            Rank = rank?.Rank,
            TeamSize = rank?.Size,
            EnemiesAbove = above,
            KnownEnemies = known,
            Crafts = me.Crafts
                .Select(c => new HistoryCraft { Name = c.Name, Type = c.Type, Br = c.Br })
                .ToList(),
        };
    }
}
