using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WtReplayStats.Localization;

/// <summary>
/// Traductions de l'interface. Les chaînes produites par le moteur (labels de buckets,
/// nations, classes, types de session, résultats) restent canoniques en français et
/// sont traduites à l'affichage via SessionName/Result/Country/CraftType/BucketLabel.
/// </summary>
public static partial class L
{
    public static IReadOnlyList<string> Languages { get; } = new[] { "fr", "en", "es", "de", "it", "ru" };

    private static Dictionary<string, string>? _strings;

    public static string Current { get; private set; } = "en";

    private static readonly Dictionary<string, Dictionary<string, string>> Dictionaries;

    static L()
    {
        Dictionaries = new Dictionary<string, Dictionary<string, string>>
        {
            ["fr"] = Fr,
            ["en"] = En,
            ["es"] = Es,
            ["de"] = De,
            ["it"] = It,
            ["ru"] = Ru,
        };

        var saved = LoadSaved();
        if (saved is not null && Languages.Contains(saved))
            Current = saved;
        else
        {
            var sys = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            Current = Languages.Contains(sys) ? sys : "en";
        }
        _strings = Dictionaries[Current];
    }

    public static void SetLanguage(string code)
    {
        if (!Dictionaries.ContainsKey(code))
            return;
        Current = code;
        _strings = Dictionaries[code];
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WtReplayStats");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "config.json"),
                JsonSerializer.Serialize(new { lang = code }));
        }
        catch
        {
            // la persistance ne doit jamais casser l'application
        }
    }

    private static string? LoadSaved()
    {
        try
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "WtReplayStats", "config.json");
            if (!File.Exists(path))
                return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.TryGetProperty("lang", out var el) &&
                   el.ValueKind == JsonValueKind.String ? el.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    public static string T(string key)
    {
        if (_strings is not null && _strings.TryGetValue(key, out var v))
            return v;
        return Dictionaries["en"].TryGetValue(key, out var e) ? e : key;
    }

    public static string T(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(key), args);

    public static IEnumerable<string> KeysOf(string lang) => Dictionaries[lang].Keys;

    /// <summary>Nom de session canonique (français, produit par le parseur) → langue courante.</summary>
    public static string SessionName(string kind) => kind switch
    {
        "Bataille aléatoire" => T("session_random"),
        "Bataille aérienne (simu)" => T("session_air"),
        "Bataille navale" => T("session_naval"),
        "Bataille personnalisée" => T("session_custom"),
        "replay serveur" => T("replay_server"),
        _ => kind,
    };

    public static string Result(string statusRaw) => statusRaw switch
    {
        "success" => T("result_victory"),
        "fail" => T("result_defeat"),
        _ => T("result_none"),
    };

    public static string ModeLabel(string mode) => mode switch
    {
        "arcade" => T("mode_arcade"),
        "realistic" => T("mode_realistic"),
        "hardcore" => T("mode_hardcore"),
        _ => mode,
    };

    /// <summary>Nation canonique (français, produite par le moteur) → langue courante.</summary>
    public static string Country(string name) => name switch
    {
        "URSS" => T("nation_ussr"),
        "Allemagne" => T("nation_germ"),
        "USA" => T("nation_us"),
        "Royaume-Uni" => T("nation_uk"),
        "France" => T("nation_fr"),
        "Japon" => T("nation_jp"),
        "Italie" => T("nation_it"),
        "Chine" => T("nation_cn"),
        "Suède" => T("nation_sw"),
        "Israël" => T("nation_il"),
        _ => name,
    };

    /// <summary>Classe de véhicule canonique (français, produite par le moteur) → langue courante.</summary>
    public static string CraftType(string name) => name switch
    {
        "Chars" => T("craft_tank"),
        "Avions" => T("craft_plane"),
        "Hélicos" => T("craft_helicopter"),
        "Navires" => T("craft_ship"),
        _ => name,
    };

    /// <summary>Message du service de mise à jour BR (canonique français) → langue courante.</summary>
    public static string BrUpdateMessage(string message)
    {
        if (message.StartsWith("Base BR déjà à jour", StringComparison.Ordinal))
            return T("br_up_to_date");
        const string prefix = "Base BR mise à jour : ";
        if (message.StartsWith(prefix, StringComparison.Ordinal))
        {
            int end = message.IndexOf(' ', prefix.Length);
            var count = end > prefix.Length ? message.Substring(prefix.Length, end - prefix.Length) : "?";
            return T("br_updated_fmt", count);
        }
        return message;
    }

    /// <summary>Label de tranche d'écart de BR (index 0..6) → langue courante.</summary>
    public static string BucketLabel(int index) =>
        index >= 0 && index <= 6 ? T($"bucket_{index + 1}") : "";
}
