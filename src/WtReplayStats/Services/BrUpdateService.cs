using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using WtReplayStats.Parsing;

namespace WtReplayStats.Services;

public sealed class BrUpdateResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = "";
    public int Count { get; init; }
    public bool Changed { get; init; }
}

/// <summary>
/// Met à jour la base véhicules → BR depuis le datamine public de gszabi99
/// (char.vromfs.bin_u/config/wpcost.blkx) : télécharge le fichier, régénère
/// le JSON (economicRank / 3 + 1, repli sur les rangs navals) et l'écrit
/// dans le dossier utilisateur si la base intégrée diffère.
/// </summary>
public static class BrUpdateService
{
    private const string MetaUrl =
        "https://api.github.com/repos/gszabi99/War-Thunder-Datamine/contents/char.vromfs.bin_u/config/wpcost.blkx";
    private const string BlobUrl = "https://api.github.com/repos/gszabi99/War-Thunder-Datamine/git/blobs/";

    public static async Task<BrUpdateResult> UpdateAsync(BrDatabase current)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WtReplayStats");
        http.Timeout = TimeSpan.FromMinutes(2);

        using var meta = JsonDocument.Parse(await http.GetStringAsync(MetaUrl));
        var sha = meta.RootElement.GetProperty("sha").GetString();

        using var req = new HttpRequestMessage(HttpMethod.Get, BlobUrl + sha);
        req.Headers.Accept.ParseAdd("application/vnd.github.raw");
        using var resp = await http.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync();
        using var wpcost = JsonDocument.Parse(stream);

        var (json, count) = GenerateBrJson(wpcost);
        // Garde-fou : une réponse vide ou très réduite (format inattendu, erreur côté source)
        // ne doit jamais remplacer la base existante.
        if (!BrDatabase.IsPlausibleSize(count, current.Count))
            return new BrUpdateResult
            {
                Success = false,
                Message = $"Base BR ignorée : {count} véhicules seulement (base actuelle : {current.Count}).",
                Count = count,
            };

        if (Matches(current, json) && current.Count == count)
            return new BrUpdateResult { Success = true, Message = "Base BR déjà à jour.", Count = count };

        var path = BrDatabase.GetUserDatabasePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Écriture atomique : un fichier temporaire puis remplacement.
        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, json, new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
        return new BrUpdateResult
        {
            Success = true,
            Message = $"Base BR mise à jour : {count} véhicules. Relancez l'analyse pour l'utiliser.",
            Count = count,
            Changed = true,
        };
    }

    /// <summary>Régénère le JSON de la base depuis un document wpcost.blkx.</summary>
    public static (string Json, int Count) GenerateBrJson(JsonDocument wpcost)
    {
        int count = 0;
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            foreach (var veh in wpcost.RootElement.EnumerateObject())
            {
                if (veh.Value.ValueKind != JsonValueKind.Object)
                    continue;
                double? ab = Rank(veh.Value, "economicRankArcade", "economicRankShipArcade");
                double? rb = Rank(veh.Value, "economicRankHistorical", "economicRankShipHistorical");
                double? sb = Rank(veh.Value, "economicRankSimulation", "economicRankShipSimulation");
                if (ab is null && rb is null && sb is null)
                    continue;
                writer.WriteStartObject(veh.Name);
                if (ab is not null) writer.WriteNumber("ab", ToBr(ab.Value));
                if (rb is not null) writer.WriteNumber("rb", ToBr(rb.Value));
                if (sb is not null) writer.WriteNumber("sb", ToBr(sb.Value));
                writer.WriteEndObject();
                count++;
            }
            writer.WriteEndObject();
        }
        return (Encoding.UTF8.GetString(ms.ToArray()), count);
    }

    /// <summary>Indique si une base fraîchement générée apporte quelque chose par rapport à <paramref name="db"/>.</summary>
    public static bool Matches(BrDatabase db, string json)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            double? Get(string key) =>
                prop.Value.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.Number
                    ? el.GetDouble()
                    : null;
            if (Get("ab") != db.GetBr(prop.Name, "arcade")
                || Get("rb") != db.GetBr(prop.Name, "realistic")
                || Get("sb") != db.GetBr(prop.Name, "hardcore"))
                return false;
        }
        return true;
    }

    private static double? Rank(JsonElement o, string primary, string fallback)
    {
        if (o.TryGetProperty(primary, out var p) && p.ValueKind == JsonValueKind.Number)
            return p.GetDouble();
        if (o.TryGetProperty(fallback, out var f) && f.ValueKind == JsonValueKind.Number)
            return f.GetDouble();
        return null;
    }

    private static double ToBr(double rank) =>
        Math.Round(rank / 3 + 1, 1, MidpointRounding.AwayFromZero);
}
