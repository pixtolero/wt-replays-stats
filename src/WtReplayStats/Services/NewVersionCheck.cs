using System.Net.Http;
using System.Text.Json;

namespace WtReplayStats.Services;

/// <summary>Vérifie sur GitHub si une version plus récente de l'application existe (tags v*).</summary>
public static class NewVersionCheck
{
    public const string Repo = "pixtolero/wt-replays-stats";
    private const string TagsUrl = $"https://api.github.com/repos/{Repo}/tags?per_page=30";

    public static Version Current =>
        typeof(NewVersionCheck).Assembly.GetName().Version is { } v
            ? new Version(v.Major, v.Minor, v.Build)
            : new Version(0, 0, 0);

    public static async Task<Version?> LatestAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WtReplayStats");
        using var doc = JsonDocument.Parse(await http.GetStringAsync(TagsUrl));
        Version? best = null;
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            var name = el.GetProperty("name").GetString();
            if (name is null || !Version.TryParse(name.TrimStart('v', 'V'), out var v))
                continue;
            if (best is null || v > best)
                best = v;
        }
        return best;
    }
}
