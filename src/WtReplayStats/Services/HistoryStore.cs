using System.IO;
using System.Text.Json;
using WtReplayStats.Models;

namespace WtReplayStats.Services;

/// <summary>
/// Historique persistant des matchs du joueur local : fichier JSON dans
/// %APPDATA%\WtReplayStats\history.json, fusionné après chaque analyse
/// (déduplication par fichier + taille + date).
/// </summary>
public static class HistoryStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static string FilePath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "WtReplayStats");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "history.json");
        }
    }

    public static List<HistoryEntry> Load(string? path = null)
    {
        path ??= FilePath;
        try
        {
            if (!File.Exists(path))
                return new List<HistoryEntry>();
            return JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(path))
                   ?? new List<HistoryEntry>();
        }
        catch
        {
            return new List<HistoryEntry>();
        }
    }

    /// <summary>Fusionne les nouveaux matchs et réécrit le fichier. Retourne le nombre d'ajouts.</summary>
    public static int MergeAndSave(List<HistoryEntry> existing, IEnumerable<HistoryEntry> incoming, string? path = null)
    {
        path ??= FilePath;
        var byKey = existing.ToDictionary(KeyOf);
        int added = 0;
        foreach (var e in incoming)
        {
            if (byKey.TryAdd(KeyOf(e), e))
                added++;
        }
        var all = byKey.Values.OrderByDescending(e => e.StartTimeUtcTicks).ToList();
        File.WriteAllText(path, JsonSerializer.Serialize(all, Options));
        return added;
    }

    public static void Clear(string? path = null)
    {
        path ??= FilePath;
        if (File.Exists(path))
            File.Delete(path);
    }

    public static string KeyOf(HistoryEntry e) =>
        $"{e.FileName}|{e.FileSizeBytes}|{e.StartTimeUtcTicks}";
}
