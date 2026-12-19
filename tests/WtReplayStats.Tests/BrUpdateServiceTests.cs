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

    [Theory]
    [InlineData(0, 5000, false)]      // base vide : refusée
    [InlineData(10, 5000, false)]     // base très amputée : refusée
    [InlineData(2499, 5000, false)]   // juste sous la moitié
    [InlineData(2500, 5000, true)]    // moitié : acceptée
    [InlineData(5200, 5000, true)]    // base qui grandit : acceptée
    [InlineData(1, 0, true)]          // pas de référence : tout non vide est accepté
    [InlineData(0, 0, false)]         // jamais une base vide
    public void IsPlausibleSize_RejectsEmptyOrTruncatedBases(int newCount, int referenceCount, bool expected)
    {
        Assert.Equal(expected, BrDatabase.IsPlausibleSize(newCount, referenceCount));
    }

    [Fact]
    public void Generate_OnUnexpectedDocument_YieldsZeroEntries_SoItCanBeRejected()
    {
        var (json, count) = BrUpdateService.GenerateBrJson(JsonDocument.Parse("""{ "message": "Not Found", "status": 404 }"""));

        Assert.Equal(0, count);
        Assert.False(BrDatabase.IsPlausibleSize(count, BrDatabase.LoadDefault().Count));
        Assert.Equal("{}", json.Replace(" ", "").Replace("\r", "").Replace("\n", ""));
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
