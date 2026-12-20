using System.IO;
using System.Text.Json;
using WtReplayStats.Models;

namespace WtReplayStats.Services;

/// <summary>
/// Historique persistant des matchs du joueur local : fichier JSON dans
/// %APPDATA%\WtReplayStats\history.json, fusionné après chaque analyse
/// (déduplication par fichier + taille + date).
///
/// Garanties :
/// - l'écriture est atomique (fichier temporaire puis remplacement) ;
/// - un fichier illisible (JSON corrompu) n'est jamais écrasé sans copie de
///   sauvegarde (history.json.corrupt-AAAAMMJJHHMMSS) ;
/// - la fusion relit toujours le contenu du disque, donc une liste « existante »
///   vide à cause d'un échec de lecture ne peut pas effacer l'historique.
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
            return ReadStrict(path) ?? new List<HistoryEntry>();
        }
        catch (JsonException)
        {
            // Fichier corrompu : on le garde de côté pour qu'il ne soit pas écrasé en silence.
            PreserveUnreadable(path);
            return new List<HistoryEntry>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fichier momentanément inaccessible : on ne le touche pas.
            return new List<HistoryEntry>();
        }
    }

    /// <summary>
    /// Fusionne les nouveaux matchs avec l'historique (disque + <paramref name="existing"/>)
    /// et réécrit le fichier de façon atomique. Retourne le nombre d'ajouts.
    /// Lève une exception d'E/S si le fichier existant est inaccessible (rien n'est alors écrit).
    /// </summary>
    public static int MergeAndSave(List<HistoryEntry> existing, IEnumerable<HistoryEntry> incoming, string? path = null)
    {
        path ??= FilePath;

        var byKey = new Dictionary<string, HistoryEntry>();

        List<HistoryEntry>? onDisk;
        try
        {
            onDisk = ReadStrict(path);
        }
        catch (JsonException)
        {
            PreserveUnreadable(path);
            onDisk = null;
        }
        if (onDisk is not null)
        {
            foreach (var e in onDisk)
                byKey.TryAdd(KeyOf(e), e);
        }
        foreach (var e in existing)
            byKey.TryAdd(KeyOf(e), e);

        int added = 0;
        foreach (var e in incoming)
        {
            if (byKey.TryAdd(KeyOf(e), e))
                added++;
        }

        var all = byKey.Values.OrderByDescending(e => e.StartTimeUtcTicks).ToList();
        WriteAtomic(path, JsonSerializer.Serialize(all, Options));
        return added;
    }

    public static void Clear(string? path = null)
    {
        path ??= FilePath;
        if (File.Exists(path))
            File.Delete(path);
    }

    // Avant 2011 (donc avant le jeu) : l'heure de début est absente ou fausse (0 dans l'en-tête = 1970).
    private static readonly long MinPlausibleStartTicks =
        new DateTime(2011, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;

    /// <summary>
    /// Clé de déduplication d'un match. L'historique ne contient que les matchs du joueur local :
    /// deux replays de la même seconde de départ sont donc la même bataille, même si le fichier a été
    /// renommé ou recopié. Sans heure de début exploitable, on retombe sur nom + taille.
    /// </summary>
    public static string KeyOf(HistoryEntry e) =>
        e.StartTimeUtcTicks >= MinPlausibleStartTicks
            ? $"t|{e.StartTimeUtcTicks}"
            : $"f|{e.FileName}|{e.FileSizeBytes}|{e.StartTimeUtcTicks}";

    /// <summary>Lit le fichier ; null s'il n'existe pas. Lève JsonException / IOException en cas de problème.</summary>
    private static List<HistoryEntry>? ReadStrict(string path)
    {
        if (!File.Exists(path))
            return null;
        var json = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(json))
            throw new JsonException("Fichier d'historique vide");
        return JsonSerializer.Deserialize<List<HistoryEntry>>(json)
               ?? throw new JsonException("Fichier d'historique invalide");
    }

    private static void WriteAtomic(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content);
        if (File.Exists(path))
            File.Replace(tmp, path, null);
        else
            File.Move(tmp, path);
    }

    private static void PreserveUnreadable(string path)
    {
        try
        {
            if (!File.Exists(path))
                return;
            var backup = $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}";
            File.Copy(path, backup, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // La sauvegarde est un plus : on n'échoue pas pour ça.
        }
    }
}
