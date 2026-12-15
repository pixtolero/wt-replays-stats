using System.IO;
using WtReplayStats.Models;
using WtReplayStats.Parsing;
using WtReplayStats.Stats;
using Xunit;

namespace WtReplayStats.Tests;

public class StatsEngineTests
{
    private static ReplayMatch Match(double? myBr, double? enemyAvgBr, string status) => new()
    {
        FileName = $"{myBr}_{enemyAvgBr}_{status}.wrpl",
        StatusRaw = status,
        MyLineupBr = myBr,
        EnemyTeamBr = enemyAvgBr is null ? null : new TeamBrStats { AvgMaxBr = enemyAvgBr },
    };

    [Fact]
    public void WinRateByDiff_AssignsBuckets()
    {
        var matches = new[]
        {
            Match(5.0, 4.0, "success"),   // −1.0 → gros downtier
            Match(5.0, 4.2, "fail"),      // −0.8
            Match(5.0, 4.7, "success"),   // −0.3
            Match(5.0, 5.0, "fail"),      // équilibré
            Match(5.0, 5.3, "success"),   // +0.3
            Match(5.0, 5.7, "fail"),      // +0.7
            Match(5.0, 6.5, "fail"),      // +1.5 gros uptier
            Match(5.0, null, "success"),  // pas de BR → ignoré
            Match(null, 5.0, "fail"),     // pas de BR → ignoré
            Match(5.0, 5.5, ""),          // sans résultat → ignoré
        };
        var s = StatsEngine.Compute(matches);

        Assert.Equal(7, s.WinRateByDiff.Sum(b => b.Matches));
        Assert.Equal(7, s.WinRateByDiff.Count);

        var bigDown = s.WinRateByDiff[0];
        Assert.Equal(1, bigDown.Matches);
        Assert.Equal(1, bigDown.Wins);

        var balanced = s.WinRateByDiff[3];
        Assert.Equal(1, balanced.Matches);
        Assert.Equal(0, balanced.Wins);

        var bigUp = s.WinRateByDiff[6];
        Assert.Equal(1, bigUp.Matches);
        Assert.Equal(0, bigUp.Wins);

        var noDiff = s.WinRateByDiff.Where(b => b.Matches > 0 && (b.MidDiff is -0.75 or -0.3 or 0.3 or 0.75));
        Assert.Equal(4, noDiff.Sum(b => b.Matches));
    }

    [Fact]
    public void UnknownVehicles_ListedAndCounted()
    {
        var known = new PlayerMatchInfo
        {
            Name = "a",
            Team = 1,
            Crafts = { new CraftInfo { Name = "us_m18_hellcat", Br = 6.0 } },
        };
        var unknownA = new PlayerMatchInfo
        {
            Name = "b",
            Team = 2,
            Crafts =
            {
                new CraftInfo { Name = "mystery_vehicle" },
                new CraftInfo { Name = "mystery_vehicle" },
            },
        };
        var unknownB = new PlayerMatchInfo
        {
            Name = "c",
            Team = 2,
            Crafts = { new CraftInfo { Name = "another_unknown", Br = null } },
        };
        var m = Match(6.0, 6.0, "success");
        m.Players.Add(known);
        m.Players.Add(unknownA);
        m.Players.Add(unknownB);

        var s = StatsEngine.Compute(new[] { m });

        Assert.Equal(3, s.UnknownCraftCount);
        Assert.Equal(new[] { "another_unknown", "mystery_vehicle" }, s.UnknownVehicles);
    }

    [Fact]
    public void Fixtures_HaveNoUnknownVehiclesAndFullBuckets()
    {
        var db = BrDatabase.LoadDefault();
        var matches = new[]
        {
            ReplayParser.ParseFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "client_1.wrpl"), db),
            ReplayParser.ParseFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "client_2.wrpl"), db),
        };
        var s = StatsEngine.Compute(matches);
        Assert.Equal(0, s.UnknownCraftCount);
        Assert.Empty(s.UnknownVehicles);
        Assert.Equal(2, s.WinRateByDiff.Sum(b => b.Matches));
    }
}
