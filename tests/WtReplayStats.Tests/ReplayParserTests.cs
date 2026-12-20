using System.IO;
using WtReplayStats.Models;
using WtReplayStats.Parsing;
using WtReplayStats.Stats;
using Xunit;

namespace WtReplayStats.Tests;

/// <summary>
/// Tests de bout en bout sur de vrais replays War Thunder
/// (fixtures issues de https://github.com/llama-for3ver/wt_replay_decoder).
/// </summary>
public class ReplayParserTests
{
    private static string Fixture(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static ReplayMatch Parse(string file)
    {
        var db = BrDatabase.LoadDefault();
        return ReplayParser.ParseFile(Fixture(file), db);
    }

    [Fact]
    public void ParsesHeader_Client1()
    {
        var m = Parse("client_1.wrpl");
        Assert.False(m.IsServerReplay);
        Assert.Equal((uint)101286, m.ReplayVersion);
        Assert.Equal("levels/avg_egypt_sinai.bin", m.Level);
        Assert.Equal("Egypt Sinai", m.MapName);
        Assert.Equal("sinai_02_Conq1", m.BattleType);
        Assert.Equal("noon", m.Environment);
        Assert.Equal("realistic", m.Mode);
        Assert.Equal("Bataille aléatoire", m.SessionKind);
        Assert.Equal(25u, m.TimeLimitMin);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1746008224).UtcDateTime, m.StartTimeUtc);
    }

    [Theory]
    [InlineData("client_1.wrpl")]
    [InlineData("client_2.wrpl")]
    public void Header_SessionType_IsReadAt0x2D8(string file)
    {
        var data = File.ReadAllBytes(Fixture(file));

        // Valeur brute à 0x2D8 : 0x20 = bataille aléatoire. À 0x2D4, le champ vaut 0.
        Assert.Equal(0x20u, BitConverter.ToUInt32(data, 0x2D8));
        Assert.Equal(0u, BitConverter.ToUInt32(data, 0x2D4));
        Assert.Equal(0x20u, ReplayHeader.Parse(data).SessionType);
    }

    [Fact]
    public void ParsesHeader_Client2()
    {
        var m = Parse("client_2.wrpl");
        Assert.False(m.IsServerReplay);
        Assert.Equal((uint)101301, m.ReplayVersion);
        Assert.Equal("levels/bulge.bin", m.Level);
        Assert.Equal("Bulge", m.MapName);
        Assert.Equal("realistic", m.Mode);
        Assert.True(m.PlanesAllowed);
        Assert.False(m.TanksAllowed);
        Assert.False(m.ShipsAllowed);
    }

    [Fact]
    public void ParsesPlayers_Client1()
    {
        var m = Parse("client_1.wrpl");
        Assert.Equal(32, m.Players.Count);
        Assert.Equal(16, m.Team1Count);
        Assert.Equal(16, m.Team2Count);
        Assert.Equal("176625161", m.AuthorUserId);
        Assert.Contains("kiTmalZ", m.AuthorName);

        var me = m.Players.Single(p => p.Id == 176625161);
        Assert.Equal("kiTmalZ", me.Name);
        Assert.Equal(1, me.Team);
        Assert.Equal(m.LocalTeam, me.Team);
        Assert.Contains(me.Crafts, c => c.Name == "us_m18_hellcat" && c.Br == 6.0);
        Assert.Equal(6.3, me.MaxBr);

        Assert.NotNull(m.MyTeamBr);
        Assert.NotNull(m.EnemyTeamBr);
        Assert.True(m.MyTeamBr!.PlayersWithBr > 0);
        Assert.True(m.MyTeamBr!.MaxBr >= me.MaxBr);
        Assert.NotNull(m.BrDiffAvg);
    }

    [Fact]
    public void ParsesPlayers_Client2()
    {
        var m = Parse("client_2.wrpl");
        Assert.Equal(18, m.Players.Count);
        Assert.Equal("fail", m.StatusRaw);
        Assert.Equal("Défaite", m.ResultLabel);
        Assert.True(m.TimePlayedSec > 500);

        var me = m.Players.Single(p => p.Id == 176625161);
        Assert.Contains(me.Crafts, c => c.Name == "pby-5" && c.Br == 1.3);
        Assert.True(me.WaitTimeSec > 0);
    }

    [Fact]
    public void ComputeTeamBr_IgnoresUnknownBr()
    {
        var players = new List<PlayerMatchInfo>
        {
            new() { Name = "a", Team = 1, Crafts = { new CraftInfo { Name = "x", Br = 5.0 } } },
            new() { Name = "b", Team = 1, Crafts = { new CraftInfo { Name = "y", Br = null } } },
            new() { Name = "c", Team = 2, Crafts = { new CraftInfo { Name = "z", Br = 7.0 } } },
        };
        var team1 = ReplayParser.ComputeTeamBr(players, 1);
        Assert.Equal(5.0, team1.AvgMaxBr);
        Assert.Equal(1, team1.PlayersWithBr);
        var team2 = ReplayParser.ComputeTeamBr(players, 2);
        Assert.Equal(7.0, team2.MaxBr);
    }

    [Fact]
    public void StatsEngine_AggregatesFixtures()
    {
        var db = BrDatabase.LoadDefault();
        var matches = new[]
        {
            ReplayParser.ParseFile(Fixture("client_1.wrpl"), db),
            ReplayParser.ParseFile(Fixture("client_2.wrpl"), db),
        };
        var s = StatsEngine.Compute(matches);
        Assert.Equal(2, s.TotalFiles);
        Assert.Equal(2, s.AnalysedMatches);
        Assert.Equal(1, s.Wins);
        Assert.Equal(1, s.Losses);
        Assert.Equal(2, s.MatchesWithBr);
        Assert.NotEmpty(s.BrDiffHistogram);
        Assert.NotEmpty(s.Maps);
    }

    [Fact]
    public void RejectsInvalidData()
    {
        var db = BrDatabase.LoadDefault();
        Assert.Throws<InvalidDataException>(() =>
            ReplayParser.ParseData("fake.wrpl", 10, new byte[] { 1, 2, 3 }, db));
    }
}
