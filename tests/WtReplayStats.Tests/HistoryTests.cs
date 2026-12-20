using System.IO;
using WtReplayStats.Models;
using WtReplayStats.Services;
using WtReplayStats.Stats;
using Xunit;

namespace WtReplayStats.Tests;

public class HistoryTests
{
    private static ReplayMatch Match(ulong id, string status, int day, long size = 1000) => new()
    {
        FileName = $"m{day}.wrpl",
        FileSizeBytes = size,
        AuthorUserId = id.ToString(),
        StatusRaw = status,
        StartTimeUtc = new DateTime(2025, 6, day, 18, 0, 0, DateTimeKind.Utc),
        MapName = "Bulge",
        Mode = "realistic",
        TimePlayedSec = 300,
        LocalTeam = 1,
        Players =
        {
            new PlayerMatchInfo
            {
                Name = "me", Id = id, Team = 1, Kills = 4, Deaths = 2, Assists = 1, Score = 800,
                Country = "ussr", SquadId = 7,
                Crafts = { new CraftInfo { Name = "t34", Type = "TANK", Br = 5.7 } },
            },
            new PlayerMatchInfo
            {
                Name = "mate", Id = 2, Team = 1, SquadId = 7, Score = 100,
                Crafts = { new CraftInfo { Name = "t34", Type = "TANK", Br = 5.7 } },
            },
            new PlayerMatchInfo
            {
                Name = "enemy", Id = 3, Team = 2, Score = 50,
                Crafts = { new CraftInfo { Name = "panther", Br = 6.5 } },
            },
        },
        MyLineupBr = 5.7,
        EnemyTeamBr = new TeamBrStats { AvgMaxBr = 6.5 },
    };

    [Fact]
    public void Mapper_ConvertsMatchToLocalPlayerEntry()
    {
        var e = HistoryMapper.FromMatch(Match(42, "success", 1));

        Assert.NotNull(e);
        Assert.Equal("m1.wrpl", e!.FileName);
        Assert.Equal(42u * 0 + new DateTime(2025, 6, 1, 18, 0, 0, DateTimeKind.Utc).Ticks, e.StartTimeUtcTicks);
        Assert.Equal("Bulge", e.MapName);
        Assert.Equal("realistic", e.Mode);
        Assert.Equal("success", e.StatusRaw);
        Assert.Equal(5.7, e.MyBr);
        Assert.Equal(6.5, e.EnemyBrAvg);
        Assert.Equal(0.8, e.BrDiffAvg!.Value, 5);
        Assert.Equal(4, e.Kills);
        Assert.Equal(2, e.Deaths);
        Assert.True(e.InSquad);
        Assert.Equal("ussr", e.Nation);
        Assert.Equal(1, e.Rank);
        Assert.Equal(2, e.TeamSize);
        Assert.Equal(1, e.EnemiesAbove);
        Assert.Equal(1, e.KnownEnemies);
        Assert.Single(e.Crafts);
        Assert.Equal("TANK", e.Crafts[0].Type);
    }

    [Fact]
    public void Mapper_ReturnsNullWithoutLocalPlayer()
    {
        var m = Match(42, "success", 1);
        m = m with { AuthorUserId = "999" };
        Assert.Null(HistoryMapper.FromMatch(m));
    }

    [Fact]
    public void Store_MergesDeduplicatesAndRoundtrips()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            var e1 = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            var e2 = HistoryMapper.FromMatch(Match(42, "fail", 2))!;
            var e2bis = HistoryMapper.FromMatch(Match(42, "fail", 2))!;

            Assert.Equal(2, HistoryStore.MergeAndSave(new List<HistoryEntry>(), new[] { e1, e2, e2bis }, path));
            Assert.Equal(0, HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { e2 }, path));

            var loaded = HistoryStore.Load(path);
            Assert.Equal(2, loaded.Count);
            Assert.Equal("m2.wrpl", loaded[0].FileName);
            Assert.Equal(5.7, loaded[1].MyBr);
        }
        finally
        {
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void Store_CorruptFile_IsBackedUpAndNotSilentlyLost()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ this is not valid json");

            Assert.Empty(HistoryStore.Load(path));

            var backups = Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".corrupt-*");
            try
            {
                Assert.Single(backups);
                Assert.Equal("{ this is not valid json", File.ReadAllText(backups[0]));
            }
            finally
            {
                foreach (var b in backups)
                    File.Delete(b);
            }
        }
        finally
        {
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void Store_MergeAfterFailedLoad_DoesNotEraseExistingHistory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            var e1 = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            var e2 = HistoryMapper.FromMatch(Match(42, "fail", 2))!;
            HistoryStore.MergeAndSave(new List<HistoryEntry>(), new[] { e1 }, path);

            // L'appelant a une liste « existante » vide (par exemple après un échec de lecture) :
            // le contenu du disque doit tout de même être conservé.
            Assert.Equal(1, HistoryStore.MergeAndSave(new List<HistoryEntry>(), new[] { e2 }, path));

            Assert.Equal(2, HistoryStore.Load(path).Count);
        }
        finally
        {
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void Store_DuplicateKeysInExistingList_DoNotThrow()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            var a = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            var b = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            var c = HistoryMapper.FromMatch(Match(42, "fail", 2))!;

            Assert.Equal(1, HistoryStore.MergeAndSave(new List<HistoryEntry> { a, b }, new[] { c }, path));
            Assert.Equal(2, HistoryStore.Load(path).Count);
        }
        finally
        {
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void Store_RenamedOrCopiedReplay_IsTheSameMatch()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            var original = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            var renamed = HistoryMapper.FromMatch(
                Match(42, "success", 1) with { FileName = "copie.wrpl", FileSizeBytes = 2048 })!;

            Assert.Equal(1, HistoryStore.MergeAndSave(new List<HistoryEntry>(), new[] { original }, path));
            Assert.Equal(0, HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { renamed }, path));
            Assert.Single(HistoryStore.Load(path));
        }
        finally
        {
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void Store_SameFileNameOnDifferentDays_AreDifferentMatches()
    {
        var a = HistoryMapper.FromMatch(Match(42, "success", 1))!;
        var b = HistoryMapper.FromMatch(Match(42, "success", 2) with { FileName = "m1.wrpl" })!;

        Assert.NotEqual(HistoryStore.KeyOf(a), HistoryStore.KeyOf(b));
    }

    [Fact]
    public void Store_WithoutUsableStartTime_FallsBackToNameAndSize()
    {
        var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var a = HistoryMapper.FromMatch(Match(42, "success", 1) with { StartTimeUtc = epoch })!;
        var b = HistoryMapper.FromMatch(Match(42, "success", 2) with { StartTimeUtc = epoch })!;
        var aCopy = HistoryMapper.FromMatch(Match(42, "success", 1) with { StartTimeUtc = epoch })!;

        Assert.NotEqual(HistoryStore.KeyOf(a), HistoryStore.KeyOf(b));   // noms différents
        Assert.Equal(HistoryStore.KeyOf(a), HistoryStore.KeyOf(aCopy));  // même nom et même taille
    }

    [Fact]
    public void Store_ExistingDuplicatesOnDisk_AreCollapsedOnNextSave()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            // Historique d'une version précédente : même bataille enregistrée sous deux noms.
            var a = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            var b = HistoryMapper.FromMatch(Match(42, "success", 1) with { FileName = "copie.wrpl" })!;
            File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new[] { a, b }));

            var c = HistoryMapper.FromMatch(Match(42, "fail", 2))!;
            HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { c }, path);

            Assert.Equal(2, HistoryStore.Load(path).Count);
        }
        finally
        {
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void Mapper_FlagsEntriesComputedFromTheLineupRank()
    {
        var withoutRank = HistoryMapper.FromMatch(Match(42, "success", 1))!;
        Assert.Equal(0, withoutRank.BrMethod);

        var m = Match(42, "success", 1);
        m.Players[0].Mrank = 10;
        Assert.Equal(1, HistoryMapper.FromMatch(m)!.BrMethod);
    }

    [Fact]
    public void Store_ReanalysedMatch_ReplacesEntryComputedWithTheOldBrMethod()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            var old = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            old.MyBr = 5.7;
            Assert.Equal(1, HistoryStore.MergeAndSave(new List<HistoryEntry>(), new[] { old }, path));

            var recalculated = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            recalculated.BrMethod = 1;
            recalculated.MyBr = 4.3;

            // Même match : ce n'est pas un ajout, mais l'entrée est mise à jour.
            Assert.Equal(0, HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { recalculated }, path));
            var stored = Assert.Single(HistoryStore.Load(path));
            Assert.Equal(1, stored.BrMethod);
            Assert.Equal(4.3, stored.MyBr);

            // Une entrée de méthode inférieure ne remplace jamais une plus récente.
            Assert.Equal(0, HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { old }, path));
            Assert.Equal(4.3, Assert.Single(HistoryStore.Load(path)).MyBr);
        }
        finally
        {
            HistoryStore.Clear(path);
        }
    }

    private static string[] DailyBackups(string path) =>
        Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".daily-*");

    [Fact]
    public void Store_KeepsOneDailyBackupOfThePreviousState()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            var e1 = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            var e2 = HistoryMapper.FromMatch(Match(42, "fail", 2))!;
            var e3 = HistoryMapper.FromMatch(Match(42, "success", 3))!;

            HistoryStore.MergeAndSave(new List<HistoryEntry>(), new[] { e1 }, path);
            Assert.Empty(DailyBackups(path)); // rien à sauvegarder au premier enregistrement

            HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { e2 }, path);
            var backup = Assert.Single(DailyBackups(path));
            Assert.Equal(1, System.Text.Json.JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(backup))!.Count);

            // Un seul fichier par jour : le deuxième enregistrement du jour ne le remplace pas.
            HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { e3 }, path);
            Assert.Single(DailyBackups(path));
            Assert.Equal(1, System.Text.Json.JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(backup))!.Count);
            Assert.Equal(3, HistoryStore.Load(path).Count);
        }
        finally
        {
            foreach (var b in DailyBackups(path))
                File.Delete(b);
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void Store_DailyBackups_KeepOnlyTheMostRecent()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            var e1 = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            var e2 = HistoryMapper.FromMatch(Match(42, "fail", 2))!;
            HistoryStore.MergeAndSave(new List<HistoryEntry>(), new[] { e1 }, path);

            for (int day = 1; day <= 10; day++)
                File.WriteAllText($"{path}.daily-202001{day:00}", "[]");

            HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { e2 }, path);

            var kept = DailyBackups(path).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToList();
            Assert.Equal(HistoryStore.DailyBackupsToKeep, kept.Count);
            Assert.Contains(kept, n => n!.EndsWith($".daily-{DateTime.Now:yyyyMMdd}"));
            Assert.DoesNotContain(kept, n => n!.EndsWith(".daily-20200101"));
        }
        finally
        {
            foreach (var b in DailyBackups(path))
                File.Delete(b);
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void Store_Save_LeavesNoTemporaryFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wt-history-{Guid.NewGuid():N}.json");
        try
        {
            var e1 = HistoryMapper.FromMatch(Match(42, "success", 1))!;
            HistoryStore.MergeAndSave(new List<HistoryEntry>(), new[] { e1 }, path);
            HistoryStore.MergeAndSave(HistoryStore.Load(path), new[] { e1 }, path);

            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            HistoryStore.Clear(path);
        }
    }

    [Fact]
    public void HistoryStats_ComputesPersonalAggregates()
    {
        var win = HistoryMapper.FromMatch(Match(42, "success", 1))!;
        var lose = HistoryMapper.FromMatch(Match(42, "fail", 2))!;
        var lose2 = HistoryMapper.FromMatch(Match(42, "fail", 3))!;

        var s = HistoryStats.Compute(new[] { lose2, win, lose });

        Assert.Equal(3, s.Total);
        Assert.Equal(3, s.WithResult);
        Assert.Equal(1, s.Wins);
        Assert.Equal(2, s.Losses);
        Assert.Equal(12, s.Kills);
        Assert.Equal(6, s.Deaths);
        Assert.Equal(2.0, s.Kd!.Value, 5);
        Assert.Equal(2, s.LongestLossStreak);
        Assert.Equal(-2, s.CurrentStreak);
        Assert.Equal(0.8, s.AvgBrDiff!.Value, 5);
        Assert.Single(s.Maps);
        Assert.Equal("Bulge", s.Maps[0].Map);
        Assert.Equal(3, s.SquadMatches);
        Assert.Equal(1, s.SquadWins);
        Assert.Equal(0, s.SoloMatches);
        Assert.Equal(1.0, s.AvgRank!.Value, 5);
        Assert.Equal(0.5, s.AvgTopPercent!.Value, 5);
        Assert.Equal(1, s.AvgEnemiesAbove!.Value, 5);
        Assert.Single(s.Nations);
        Assert.Equal("URSS", s.Nations[0].Name);
        Assert.Equal("Chars", s.Classes[0].Name);
        Assert.NotNull(s.KillDeathSeries);
        Assert.Equal(new DateTime(2025, 6, 1, 18, 0, 0, DateTimeKind.Utc), s.FirstMatch);
        Assert.Equal(new DateTime(2025, 6, 3, 18, 0, 0, DateTimeKind.Utc), s.LastMatch);
    }

    [Fact]
    public void HistoryStats_BucketsCarryKd()
    {
        var win = HistoryMapper.FromMatch(Match(42, "success", 1))!;
        var s = HistoryStats.Compute(new[] { win });

        var bucket = s.WinRateByDiff.Single(b => b.Matches > 0);
        Assert.Equal(1, bucket.Matches);
        Assert.Equal(1, bucket.Wins);
        Assert.Equal(2.0, bucket.Kd!.Value, 5);
    }

    [Fact]
    public void HistoryStats_KdIsUndefinedWhenThereAreNoDeaths()
    {
        var entry = HistoryMapper.FromMatch(Match(42, "success", 1))!;
        entry.Kills = 5;
        entry.Deaths = 0;

        var stats = HistoryStats.Compute(new[] { entry });

        Assert.Null(stats.Kd);
        Assert.Null(stats.Maps.Single().Kd);
        Assert.Null(stats.Nations.Single().Kd);
        Assert.Null(stats.Classes.Single().Kd);
        Assert.Null(stats.WinRateByDiff.Single(b => b.Matches == 1).Kd);
    }
    [Fact]
    public void RollingRatio_UsesASlidingWindowAndSkipsShortWindows()
    {
        var num = new double[] { 1, 0, 1, 1, 0, 1 };
        var den = new double[] { 1, 1, 1, 1, 1, 1 };

        var r = HistoryStats.RollingRatio(num, den, window: 4, minCount: 3);

        // positions 2..5 : fenêtres [1,0,1] [1,0,1,1] [0,1,1,0] [1,1,0,1]
        Assert.Equal(4, r.Count);
        Assert.Equal(2.0 / 3, r[0], 6);
        Assert.Equal(3.0 / 4, r[1], 6);
        Assert.Equal(2.0 / 4, r[2], 6);
        Assert.Equal(3.0 / 4, r[3], 6);
    }

    [Fact]
    public void RollingRatio_SkipsWindowsWithoutDenominator()
    {
        var r = HistoryStats.RollingRatio(new double[] { 3, 2, 1 }, new double[] { 0, 0, 1 }, 5, 1);

        Assert.Single(r);
        Assert.Equal(6.0, r[0], 6);
        Assert.Empty(HistoryStats.RollingRatio(new double[] { 1 }, new double[] { 1 }, 5, 2));
    }

    [Fact]
    public void HistoryStats_BuildsRollingSeriesInChronologicalOrder()
    {
        var entries = new List<HistoryEntry>();
        for (int i = 0; i < 12; i++)
        {
            entries.Add(new HistoryEntry
            {
                FileName = $"r{i}.wrpl",
                StartTimeUtcTicks = new DateTime(2025, 6, 1 + i, 18, 0, 0, DateTimeKind.Utc).Ticks,
                StatusRaw = i % 2 == 0 ? "success" : "fail",
                Kills = 4,
                Deaths = 2,
                BrDiffAvg = 0.3,
            });
        }
        entries.Reverse();

        var s = HistoryStats.Compute(entries);

        Assert.Equal(12 - HistoryStats.RollingMinMatches + 1, s.RollingWinRate.Count);
        Assert.Equal(60.0, s.RollingWinRate[0], 6); // 3 victoires sur les 5 premiers matchs
        Assert.All(s.RollingKd, v => Assert.Equal(2.0, v, 6));
        Assert.All(s.RollingBrDiff, v => Assert.Equal(0.3, v, 6));
    }

    [Theory]
    [InlineData(0, 12, null, null, 0, 12)]
    [InlineData(2, 3, null, null, 0, 3)]
    [InlineData(0, 0.4, null, null, 0, 1)]
    [InlineData(-0.5, 0.8, null, null, -0.5, 0.8)]
    [InlineData(-0.5, -0.2, null, null, -0.5, 0)]
    [InlineData(10, 40, 0.0, 100.0, 0, 100)]
    public void TimeSeriesChart_ComputesTheValueRange(
        double dataMin, double dataMax, double? fixedMin, double? fixedMax, double expMin, double expMax)
    {
        var (min, max) = WtReplayStats.Controls.TimeSeriesChart.ComputeRange(dataMin, dataMax, fixedMin, fixedMax);

        Assert.Equal(expMin, min, 6);
        Assert.Equal(expMax, max, 6);
    }
    [Fact]
    public void DailyCounts_FillsEmptyDaysAndKeepsOnlyTheLastDays()
    {
        var days = new[]
        {
            new DateTime(2025, 6, 1, 9, 0, 0), new DateTime(2025, 6, 1, 21, 0, 0),
            new DateTime(2025, 6, 4, 12, 0, 0),
        };

        var all = HistoryStats.DailyCounts(days, 60, out var first);
        Assert.Equal(new DateTime(2025, 6, 1), first);
        Assert.Equal(new double[] { 2, 0, 0, 1 }, all);

        var last2 = HistoryStats.DailyCounts(days, 2, out var first2);
        Assert.Equal(new DateTime(2025, 6, 3), first2);
        Assert.Equal(new double[] { 0, 1 }, last2);

        Assert.Empty(HistoryStats.DailyCounts(Array.Empty<DateTime>(), 60, out var none));
        Assert.Null(none);
    }

    [Fact]
    public void HistoryStats_BuildsBrAndActivitySeries()
    {
        var entries = new List<HistoryEntry>
        {
            new() { FileName = "b.wrpl", StartTimeUtcTicks = new DateTime(2025, 6, 2, 12, 0, 0, DateTimeKind.Utc).Ticks, MyBr = 6.3, EnemyBrAvg = 6.7 },
            new() { FileName = "a.wrpl", StartTimeUtcTicks = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc).Ticks, MyBr = 5.7, EnemyBrAvg = 5.3 },
            new() { FileName = "c.wrpl", StartTimeUtcTicks = new DateTime(2025, 6, 3, 12, 0, 0, DateTimeKind.Utc).Ticks, MyBr = 6.3 },
        };

        var s = HistoryStats.Compute(entries);

        Assert.Equal(new[] { 5.7, 6.3 }, s.MyBrSeries);
        Assert.Equal(new[] { 5.3, 6.7 }, s.EnemyBrSeries);
        Assert.Equal(3, s.DailyMatches.Sum(), 6);
        Assert.NotNull(s.DailyFirstDay);
    }
}
