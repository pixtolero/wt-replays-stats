using System.Text.Json;
using WtReplayStats.Parsing;
using WtReplayStats.Services;
using Xunit;

namespace WtReplayStats.Tests;

public class BrUpdateServiceTests
{
    private const string Wpcost = """
    {
      "us_m18_hellcat": { "economicRankArcade": 13, "economicRankHistorical": 15, "economicRankSimulation": 15 },
      "germ_tiger": { "economicRankHistorical": 17 },
      "ship_only": { "economicRankShipHistorical": 11 },
      "no_rank": { "premium": true },
      "not_an_object": 5
    }
    """;

    [Fact]
    public void Generate_MapsRanksToBrGrid()
    {
        var (json, count) = BrUpdateService.GenerateBrJson(JsonDocument.Parse(Wpcost));

        Assert.Equal(3, count);
        using var doc = JsonDocument.Parse(json);
        var hellcat = doc.RootElement.GetProperty("us_m18_hellcat");
        Assert.Equal(5.3, hellcat.GetProperty("ab").GetDouble(), 5);
        Assert.Equal(6.0, hellcat.GetProperty("rb").GetDouble(), 5);
        Assert.Equal(6.0, hellcat.GetProperty("sb").GetDouble(), 5);
    }

    [Fact]
    public void Generate_FallsBackToShipRanks()
    {
        var (json, _) = BrUpdateService.GenerateBrJson(JsonDocument.Parse(Wpcost));

        using var doc = JsonDocument.Parse(json);
        var ship = doc.RootElement.GetProperty("ship_only");
        Assert.False(ship.TryGetProperty("ab", out _));
        Assert.Equal(4.7, ship.GetProperty("rb").GetDouble(), 5);
        Assert.False(ship.TryGetProperty("sb", out _));
    }

    [Fact]
    public void Generate_UsesExactRankWhenNotMultipleOf3()
    {
        var (json, _) = BrUpdateService.GenerateBrJson(JsonDocument.Parse(Wpcost));

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(6.7, doc.RootElement.GetProperty("germ_tiger").GetProperty("rb").GetDouble(), 5);
    }

    [Fact]
    public void Generate_ExcludesEntriesWithoutAnyRank()
    {
        var (json, _) = BrUpdateService.GenerateBrJson(JsonDocument.Parse(Wpcost));

        using var doc = JsonDocument.Parse(json);
        Assert.False(doc.RootElement.TryGetProperty("no_rank", out _));
        Assert.False(doc.RootElement.TryGetProperty("not_an_object", out _));
    }

    [Fact]
    public void Matches_DetectsIdenticalAndDifferentBases()
    {
        var db = BrDatabase.LoadDefault();
        var same = BrUpdateService.GenerateBrJson(JsonDocument.Parse(
            """{ "us_m18_hellcat": { "economicRankArcade": 13, "economicRankHistorical": 15, "economicRankSimulation": 15 } }"""));
        var changed = BrUpdateService.GenerateBrJson(JsonDocument.Parse(
            """{ "us_m18_hellcat": { "economicRankArcade": 13, "economicRankHistorical": 16, "economicRankSimulation": 15 } }"""));

        Assert.True(BrUpdateService.Matches(db, same.Json));
        Assert.False(BrUpdateService.Matches(db, changed.Json));
    }
}
