using System.Linq;
using WtReplayStats.Localization;
using Xunit;

namespace WtReplayStats.Tests;

public class LocalizationTests
{
    [Fact]
    public void AllLanguages_HaveTheSameKeys()
    {
        var reference = L.KeysOf("fr").ToHashSet();
        foreach (var lang in L.Languages.Where(l => l != "fr"))
        {
            var keys = L.KeysOf(lang).ToHashSet();
            Assert.True(keys.SetEquals(reference),
                $"{lang}: missing [{string.Join(", ", reference.Except(keys))}] " +
                $"extra [{string.Join(", ", keys.Except(reference))}]");
        }
    }

    [Fact]
    public void T_TranslatesAndFallsBackToKey()
    {
        L.SetLanguage("fr");
        Assert.Equal("Taux de victoire", L.T("card_winrate"));
        L.SetLanguage("en");
        Assert.Equal("Win rate", L.T("card_winrate"));
        Assert.Equal("bad_key", L.T("bad_key"));
        L.SetLanguage("en");
    }

    [Fact]
    public void Helpers_MapCanonicalStrings()
    {
        L.SetLanguage("en");
        Assert.Equal("Random battle", L.SessionName("Bataille aléatoire"));
        Assert.Equal("server replay", L.SessionName("replay serveur"));
        Assert.Equal("Inconnu", L.SessionName("Inconnu"));
        Assert.Equal("Victory", L.Result("success"));
        Assert.Equal("Defeat", L.Result("fail"));
        Assert.Equal("—", L.Result(""));
        Assert.Equal("USSR", L.Country("URSS"));
        Assert.Equal("Tanks", L.CraftType("Chars"));
        Assert.Equal("≤ −1.0 (big downtier)", L.BucketLabel(0));
        Assert.Equal("≥ +1.0 (big uptier)", L.BucketLabel(6));
        Assert.Equal("", L.BucketLabel(7));
        Assert.Equal("Realistic", L.ModeLabel("realistic"));
        L.SetLanguage("en");
    }
}
