using System.IO;
using System.Text.Json;

namespace WtReplayStats.Parsing;

/// <summary>
/// Base véhicules → Battle Rating, extraite du datamine War Thunder
/// (char.vromfs.bin_u/config/wpcost.blkx, economicRank / 3 + 1).
/// </summary>
public sealed class BrDatabase
{
    private readonly Dictionary<string, BrEntry> _entries = new(StringComparer.Ordinal);
    public string SourceVersion { get; private set; } = "";

    public sealed record BrEntry(double? Ab, double? Rb, double? Sb);

    public int Count => _entries.Count;

    public static BrDatabase LoadDefault()
    {
        var db = new BrDatabase();
        var asm = typeof(BrDatabase).Assembly;
        using var stream = asm.GetManifestResourceStream("WtReplayStats.Data.brdb.json")
            ?? throw new InvalidDataException("Ressource brdb.json introuvable");
        using var doc = JsonDocument.Parse(stream);
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            double? Get(string key) =>
                prop.Value.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.Number
                    ? el.GetDouble()
                    : null;
            db._entries[prop.Name] = new BrEntry(Get("ab"), Get("rb"), Get("sb"));
        }
        db.SourceVersion = "2.63.0.5";
        return db;
    }

    /// <summary>Charge une base externe depuis le dossier utilisateur si elle existe.</summary>
    public static BrDatabase LoadWithOverride()
    {
        try
        {
            var path = GetUserDatabasePath();
            if (File.Exists(path))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var db = new BrDatabase();
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    double? Get(string key) =>
                        prop.Value.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.Number
                            ? el.GetDouble()
                            : null;
                    db._entries[prop.Name] = new BrEntry(Get("ab"), Get("rb"), Get("sb"));
                }
                db.SourceVersion = "fichier externe";
                return db;
            }
        }
        catch
        {
            // base externe invalide : on retombe sur la base intégrée
        }
        return LoadDefault();
    }

    public static string GetUserDatabasePath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WtReplayStats", "brdb.json");

    public double? GetBr(string vehicle, string mode)
    {
        if (!_entries.TryGetValue(vehicle, out var e))
            return null;
        return mode switch
        {
            "arcade" => e.Ab,
            "realistic" => e.Rb,
            "hardcore" => e.Sb,
            _ => e.Rb,
        };
    }
}
