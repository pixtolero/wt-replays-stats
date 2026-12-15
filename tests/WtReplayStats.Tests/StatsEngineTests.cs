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

    private static ReplayMatch AuthorMatch(ulong id, int kills, int deaths, int assists, int score) => new()
    {
        FileName = $"author_{id}.wrpl",
        AuthorUserId = id.ToString(),
        StatusRaw = "success",
        Players =
        {
            new PlayerMatchInfo { Name = "me", Id = id, Team = 1, Kills = kills, Deaths = deaths, Assists = assists, Score = score },
            new PlayerMatchInfo { Name = "other", Id = 999, Team = 2, Kills = 10, Deaths = 1, Score = 9999 },
        },
    };

    [Fact]
    public void AuthorStats_AggregatesKd()
    {
        var s = StatsEngine.Compute(new[]
        {
            AuthorMatch(42, 5, 2, 3, 1000),
            AuthorMatch(42, 2, 0, 1, 500),
            AuthorMatch(42, 9, 3, 0, 1500),
        });

        Assert.Equal(3, s.AuthorMatches);
        Assert.Equal(16, s.AuthorKills);
        Assert.Equal(5, s.AuthorDeaths);
        Assert.Equal(4, s.AuthorAssists);
        Assert.Equal(1000, s.AuthorAvgScore, 1);
        Assert.Equal(3.2, s.AuthorKd!.Value, 5);
    }

    [Fact]
    public void AuthorStats_IgnoresMatchesWithoutLocalPlayer()
    {
        var m = AuthorMatch(42, 5, 2, 3, 1000);
        var withoutMe = new ReplayMatch
        {
            FileName = "ghost.wrpl",
            AuthorUserId = "4242",
            StatusRaw = "success",
            Players = { new PlayerMatchInfo { Name = "other", Id = 999, Team = 1, Kills = 10, Deaths = 0, Score = 5 } },
        };

        var s = StatsEngine.Compute(new[] { m, withoutMe });

        Assert.Equal(1, s.AuthorMatches);
        Assert.Equal(5, s.AuthorKills);
        Assert.Equal(2, s.AuthorDeaths);
        Assert.Equal(2.5, s.AuthorKd!.Value, 5);
    }

    [Fact]
    public void Fixtures_IdentifyLocalPlayer()
    {
        var db = BrDatabase.LoadDefault();
        var matches = new[]
        {
            ReplayParser.ParseFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "client_1.wrpl"), db),
            ReplayParser.ParseFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "client_2.wrpl"), db),
        };
        var s = StatsEngine.Compute(matches);
        Assert.Equal(2, s.AuthorMatches);
        Assert.True(s.AuthorKills + s.AuthorDeaths > 0);
        Assert.NotNull(s.AuthorKd);
    }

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
