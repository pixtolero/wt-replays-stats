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
    public void TopPlayers_RanksByKillsAcrossMatches()
    {
        var s = StatsEngine.Compute(new[]
        {
            AuthorMatch(42, 5, 2, 3, 1000),
            AuthorMatch(42, 2, 0, 1, 500),
        });

        Assert.Equal(2, s.TopPlayers.Count);
        var me = s.TopPlayers.Single(p => p.Name == "me");
        Assert.Equal(7, me.Kills);
        Assert.Equal(2, me.Deaths);
        Assert.Equal(2, me.Matches);
        Assert.Equal(750, me.AvgScore, 1);
        var other = s.TopPlayers.Single(p => p.Name == "other");
        Assert.Equal(20, other.Kills);
        Assert.Equal(2, other.Matches);
        Assert.True(s.TopPlayers[0].Kills >= s.TopPlayers[1].Kills);
    }

    [Fact]
    public void Vehicles_AggregatePerCraft()
    {
        var m = Match(6.0, 6.0, "success");
        m.Players.Add(new PlayerMatchInfo
        {
            Name = "a",
            Id = 1,
            Team = 1,
            Kills = 4,
            Deaths = 2,
            Score = 800,
            Crafts = { new CraftInfo { Name = "us_m18_hellcat", Br = 6.0 }, new CraftInfo { Name = "p-47d", Br = 5.0 } },
        });
        m.Players.Add(new PlayerMatchInfo
        {
            Name = "b",
            Id = 2,
            Team = 2,
            Kills = 1,
            Deaths = 3,
            Score = 200,
            Crafts = { new CraftInfo { Name = "us_m18_hellcat", Br = 6.0 } },
        });

        var s = StatsEngine.Compute(new[] { m });

        var hellcat = s.Vehicles.Single(v => v.Vehicle == "us_m18_hellcat");
        Assert.Equal(2, hellcat.Matches);
        Assert.Equal(5, hellcat.Kills);
        Assert.Equal(5, hellcat.Deaths);
        Assert.Equal(1.0, hellcat.Kd!.Value, 5);
        var p47 = s.Vehicles.Single(v => v.Vehicle == "p-47d");
        Assert.Equal(1, p47.Matches);
        Assert.Equal(4, p47.Kills);
        Assert.Equal(2, p47.Deaths);
    }

    [Fact]
    public void KillDeathSeries_CumulativeOverTime()
    {
        var early = AuthorMatch(42, 2, 1, 0, 100);
        var late = AuthorMatch(42, 3, 2, 0, 200);
        early = early with { StartTimeUtc = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc) };
        late = late with { StartTimeUtc = new DateTime(2025, 2, 1, 12, 0, 0, DateTimeKind.Utc) };
        var outOfOrder = new List<ReplayMatch> { late, early };

        var s = StatsEngine.Compute(outOfOrder);

        Assert.NotNull(s.KillDeathSeries);
        Assert.Equal(2, s.KillDeathSeries!.Count);
        var kills = s.KillDeathSeries.Single(t => t.Label == "Kills cumulés").Values;
        Assert.Equal(new[] { 2.0, 5.0 }, kills);
        var deaths = s.KillDeathSeries.Single(t => t.Label == "Morts cumulées").Values;
        Assert.Equal(new[] { 1.0, 3.0 }, deaths);
        Assert.Equal(early.StartTimeUtc, s.TimelineFirst);
        Assert.Equal(late.StartTimeUtc, s.TimelineLast);
    }

    [Fact]
    public void Maps_IncludeKd()
    {
        var m = Match(6.0, 6.0, "success");
        m.Players.Add(new PlayerMatchInfo { Name = "a", Id = 1, Team = 1, Kills = 4, Deaths = 2 });
        m.Players.Add(new PlayerMatchInfo { Name = "b", Id = 2, Team = 2, Kills = 1, Deaths = 3 });
        m = m with { MapName = "Bulge" };

        var s = StatsEngine.Compute(new[] { m });

        var bulge = s.Maps.Single(x => x.Map == "Bulge");
        Assert.Equal(5, bulge.Kills);
        Assert.Equal(5, bulge.Deaths);
        Assert.Equal(1.0, bulge.Kd!.Value, 5);
    }

    private static PlayerMatchInfo Player(ulong id, int team, double? br, ulong squad = 0,
        int kills = 0, int deaths = 0) => new()
    {
        Name = "p" + id,
        Id = id,
        Team = team,
        SquadId = squad,
        Kills = kills,
        Deaths = deaths,
        Crafts = { new CraftInfo { Name = "v" + id, Br = br } },
    };

    [Fact]
    public void SquadStats_DetectedForAuthor()
    {
        var inSquad = new ReplayMatch
        {
            FileName = "squad.wrpl",
            AuthorUserId = "42",
            StatusRaw = "success",
            Players =
            {
                Player(42, 1, 6.0, squad: 7),
                Player(43, 1, 6.0, squad: 7),
                Player(44, 2, 6.0),
            },
        };
        var solo = new ReplayMatch
        {
            FileName = "solo.wrpl",
            AuthorUserId = "42",
            StatusRaw = "fail",
            Players =
            {
                Player(42, 1, 6.0),
                Player(44, 2, 6.0),
            },
        };
        var squadOfOne = new ReplayMatch
        {
            FileName = "squad1.wrpl",
            AuthorUserId = "42",
            StatusRaw = "fail",
            Players =
            {
                Player(42, 1, 6.0, squad: 9),
                Player(44, 2, 6.0),
            },
        };

        var s = StatsEngine.Compute(new[] { inSquad, solo, squadOfOne });

        Assert.Equal(1, s.SquadMatches);
        Assert.Equal(1, s.SquadWins);
        Assert.Equal(2, s.SoloMatches);
        Assert.Equal(0, s.SoloWins);
        Assert.Equal(0.0, s.SoloWinRate!.Value, 5);
        Assert.Equal(1.0, s.SquadWinRate!.Value, 5);
    }

    [Fact]
    public void TeamImbalance_DetectedAndHistogrammed()
    {
        var balanced = new ReplayMatch
        {
            FileName = "bal.wrpl",
            StatusRaw = "success",
            Players =
            {
                Player(1, 1, 6.0),
                Player(2, 2, 6.0),
            },
        };
        var unbalanced = new ReplayMatch
        {
            FileName = "unbal.wrpl",
            StatusRaw = "fail",
            Players =
            {
                Player(1, 1, 6.3),
                Player(2, 1, 6.3),
                Player(3, 2, 5.0),
            },
        };

        var s = StatsEngine.Compute(new[] { balanced, unbalanced });

        Assert.Equal(1, s.UnbalancedMatches);
        Assert.Equal(0.65, s.AvgTeamImbalance!.Value, 5);
        Assert.Equal(1.3, s.MaxTeamImbalance!.Value, 5);
        Assert.NotEmpty(s.TeamImbalanceHistogram);
        Assert.Equal(2, s.TeamImbalanceHistogram.Sum(b => b.Count));
    }

    [Fact]
    public void WinRateByDiff_AggregatesAuthorKd()
    {
        var downtiered = Match(5.0, 4.0, "success");
        downtiered.Players.Add(new PlayerMatchInfo
        {
            Name = "me", Id = 42, Team = 1, Kills = 6, Deaths = 2,
        });
        downtiered = downtiered with { AuthorUserId = "42" };
        var uptiered = Match(5.0, 6.5, "fail");
        uptiered.Players.Add(new PlayerMatchInfo
        {
            Name = "me", Id = 42, Team = 1, Kills = 1, Deaths = 4,
        });
        uptiered = uptiered with { AuthorUserId = "42" };

        var s = StatsEngine.Compute(new[] { downtiered, uptiered });

        var bigDown = s.WinRateByDiff[0];
        Assert.Equal(1, bigDown.Matches);
        Assert.Equal(3.0, bigDown.Kd!.Value, 5);
        var bigUp = s.WinRateByDiff[6];
        Assert.Equal(1, bigUp.Matches);
        Assert.Equal(0.25, bigUp.Kd!.Value, 5);
    }

    [Fact]
    public void AuthorRank_Aggregated()
    {
        var best = new ReplayMatch
        {
            FileName = "best.wrpl",
            AuthorUserId = "42",
            StatusRaw = "success",
            Players =
            {
                new PlayerMatchInfo { Name = "me", Id = 42, Team = 1, Score = 500 },
                new PlayerMatchInfo { Name = "a", Id = 2, Team = 1, Score = 100 },
                new PlayerMatchInfo { Name = "b", Id = 3, Team = 1, Score = 50 },
                new PlayerMatchInfo { Name = "c", Id = 4, Team = 1, Score = 10 },
            },
        };
        var worst = new ReplayMatch
        {
            FileName = "worst.wrpl",
            AuthorUserId = "42",
            StatusRaw = "fail",
            Players =
            {
                new PlayerMatchInfo { Name = "me", Id = 42, Team = 1, Score = 5 },
                new PlayerMatchInfo { Name = "a", Id = 2, Team = 1, Score = 300 },
                new PlayerMatchInfo { Name = "b", Id = 3, Team = 1, Score = 200 },
                new PlayerMatchInfo { Name = "c", Id = 4, Team = 1, Score = 100 },
            },
        };

        var s = StatsEngine.Compute(new[] { best, worst });

        Assert.Equal(2.5, s.AvgAuthorRank!.Value, 5);
        Assert.Equal(0.625, s.AvgAuthorTopPercent!.Value, 5);
    }

    [Fact]
    public void ByHourAndDay_AggregatedFromLocalTime()
    {
        var morning = AuthorMatch(42, 2, 1, 0, 100) with
        {
            StartTimeUtc = new DateTime(2025, 1, 1, 10, 0, 0, DateTimeKind.Utc), // mercredi
        };
        var evening = AuthorMatch(42, 3, 2, 0, 200) with
        {
            StartTimeUtc = new DateTime(2025, 1, 1, 20, 0, 0, DateTimeKind.Utc), // mercredi
        };

        var s = StatsEngine.Compute(new[] { morning, evening });

        Assert.Equal(2, s.ByHour.Count);
        Assert.Equal(1, s.ByHour.Count(h => h.Hour == 10));
        Assert.Equal(1, s.ByHour.Count(h => h.Hour == 20));
        Assert.All(s.ByHour, h => Assert.Equal(1, h.Matches));
        Assert.Single(s.ByDay);
        Assert.Equal(DayOfWeek.Wednesday, s.ByDay[0].Day);
        Assert.Equal(2, s.ByDay[0].Matches);
        Assert.Equal(2, s.ByDay[0].Wins);
    }

    [Fact]
    public void Maps_HaveWinRate()
    {
        var lost = Match(6.0, 6.0, "fail") with { MapName = "Bulge" };
        var won = Match(6.0, 6.0, "success") with { MapName = "Bulge" };

        var s = StatsEngine.Compute(new[] { lost, won, lost });

        var bulge = s.Maps.Single(x => x.Map == "Bulge");
        Assert.Equal(3, bulge.Matches);
        Assert.Equal(1, bulge.Wins);
        Assert.Equal(1.0 / 3, bulge.WinRate, 5);
    }

    private static DateTime D(int day) => new(2025, 1, day, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Streaks_ComputedInChronologicalOrder()
    {
        var m1 = AuthorMatch(42, 1, 0, 0, 10) with { StatusRaw = "success", StartTimeUtc = D(1) };
        var m2 = AuthorMatch(42, 1, 0, 0, 10) with { StatusRaw = "success", StartTimeUtc = D(2) };
        var m3 = AuthorMatch(42, 1, 0, 0, 10) with { StatusRaw = "fail", StartTimeUtc = D(3) };
        var m4 = AuthorMatch(42, 1, 0, 0, 10) with { StatusRaw = "success", StartTimeUtc = D(4) };
        var m5 = AuthorMatch(42, 1, 0, 0, 10) with { StatusRaw = "success", StartTimeUtc = D(5) };
        var m6 = AuthorMatch(42, 1, 0, 0, 10) with { StatusRaw = "success", StartTimeUtc = D(6) };

        var s = StatsEngine.Compute(new[] { m4, m1, m6, m2, m5, m3 });

        Assert.Equal(3, s.LongestWinStreak);
        Assert.Equal(1, s.LongestLossStreak);
        Assert.Equal(3, s.CurrentStreak);
    }

    [Fact]
    public void AuthorScorePerMin_Computed()
    {
        var fast = AuthorMatch(42, 1, 0, 0, 1000) with { TimePlayedSec = 120 };
        var slow = AuthorMatch(42, 1, 0, 0, 600) with { TimePlayedSec = 300 };
        var noTime = AuthorMatch(42, 1, 0, 0, 500) with { TimePlayedSec = 0 };

        var s = StatsEngine.Compute(new[] { fast, slow, noTime });

        Assert.Equal(310, s.AvgAuthorScorePerMin!.Value, 5);
    }

    [Fact]
    public void NationsAndClasses_GroupedByAuthorLineup()
    {
        var m = new ReplayMatch
        {
            FileName = "nat.wrpl",
            AuthorUserId = "42",
            StatusRaw = "success",
            Players =
            {
                new PlayerMatchInfo
                {
                    Name = "me", Id = 42, Team = 1, Kills = 4, Deaths = 2, Country = "ussr",
                    Crafts =
                    {
                        new CraftInfo { Name = "t34", Type = "TANK", Br = 5.7 },
                        new CraftInfo { Name = "il2", Type = "PLANE", Br = 4.0 },
                    },
                },
                new PlayerMatchInfo
                {
                    Name = "e", Id = 2, Team = 2, Kills = 1, Deaths = 1,
                    Crafts = { new CraftInfo { Name = "x", Br = 5.7 } },
                },
            },
        };

        var s = StatsEngine.Compute(new[] { m });

        var urss = s.MyNations.Single();
        Assert.Equal("URSS", urss.Name);
        Assert.Equal(1, urss.Matches);
        Assert.Equal(4, urss.Kills);
        Assert.Equal(2, urss.Deaths);
        Assert.Equal(2.0, urss.Kd!.Value, 5);
        Assert.Equal(2, s.MyClasses.Count);
        Assert.Equal("Avions", s.MyClasses[0].Name);
        Assert.Equal("Chars", s.MyClasses[1].Name);
    }

    [Fact]
    public void EnemiesAboveMyBr_Counted()
    {
        var m = new ReplayMatch
        {
            FileName = "up.wrpl",
            AuthorUserId = "42",
            StatusRaw = "success",
            MyLineupBr = 6.0,
            LocalTeam = 1,
            Players =
            {
                new PlayerMatchInfo { Name = "me", Id = 42, Team = 1, Score = 10, Crafts = { new CraftInfo { Name = "v", Br = 6.0 } } },
                new PlayerMatchInfo { Name = "a", Id = 2, Team = 2, Score = 5, Crafts = { new CraftInfo { Name = "x", Br = 6.5 } } },
                new PlayerMatchInfo { Name = "b", Id = 3, Team = 2, Score = 5, Crafts = { new CraftInfo { Name = "y", Br = 6.0 } } },
                new PlayerMatchInfo { Name = "c", Id = 4, Team = 2, Score = 5, Crafts = { new CraftInfo { Name = "z" } } },
            },
        };

        var s = StatsEngine.Compute(new[] { m });

        Assert.Equal(1, s.AvgEnemiesAboveMyBr!.Value, 5);
        Assert.Equal(2, s.AvgKnownEnemies!.Value, 5);
    }

    [Fact]
    public void PrettifyCountryAndCraftType_MapKnownValues()
    {
        Assert.Equal("Allemagne", StatsEngine.PrettifyCountry("germ"));
        Assert.Equal("URSS", StatsEngine.PrettifyCountry("USSR"));
        Assert.Equal("?", StatsEngine.PrettifyCountry(""));
        // Types réellement présents dans les replays (crafts_info.type)
        foreach (var t in new[] { "tank", "heavy_tank", "tank_destroyer", "SPAA" })
            Assert.Equal("Chars", StatsEngine.PrettifyCraftType(t));
        foreach (var t in new[] { "fighter", "bomber", "assault" })
            Assert.Equal("Avions", StatsEngine.PrettifyCraftType(t));
        Assert.Equal("Chars", StatsEngine.PrettifyCraftType("TANK"));
        Assert.Equal("Avions", StatsEngine.PrettifyCraftType("plane"));
        Assert.Equal("Hélicos", StatsEngine.PrettifyCraftType("Helicopter"));
        Assert.Equal("Navires", StatsEngine.PrettifyCraftType("torpedo_boat"));
        Assert.Equal("mystery", StatsEngine.PrettifyCraftType("mystery"));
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

    [Fact]
    public void KillDeathRatios_AreUndefinedWhenThereAreNoDeaths()
    {
        var match = AuthorMatch(42, 5, 0, 1, 1000) with { MapName = "Test map" };
        match.Players[0].Country = "fr";
        match.Players[0].Crafts.Add(new CraftInfo { Name = "test_tank", Type = "tank" });
        // The map K/D aggregates every player, so keep the opponent at zero deaths too.
        match.Players[1].Deaths = 0;

        var stats = StatsEngine.Compute(new[] { match });

        Assert.Null(stats.AuthorKd);
        Assert.Null(stats.TopPlayers.Single(p => p.Name == "me").Kd);
        Assert.Null(stats.Maps.Single(m => m.Map == "Test map").Kd);
        Assert.Null(stats.MyNations.Single(n => n.Name == "France").Kd);
        Assert.Null(stats.MyClasses.Single(c => c.Name == "Chars").Kd);
        Assert.Null(StatsEngine.BuildDiffBuckets(new[] { (Diff: 0.0, Win: true, Kills: 5, Deaths: 0) })
            .Single(b => b.Matches == 1).Kd);
    }
}
