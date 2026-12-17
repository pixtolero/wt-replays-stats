using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using WtReplayStats.Models;
using WtReplayStats.Parsing;
using WtReplayStats.Services;
using WtReplayStats.Stats;

namespace WtReplayStats;

public sealed class MatchRow
{
    private static readonly SolidColorBrush DownTierBrush = Frozen(Color.FromRgb(0x1E, 0x8E, 0x3E));
    public static readonly Brush UpTierBrush = Frozen(Color.FromRgb(0xD9, 0x30, 0x25));
    public static readonly Brush WinBrush = Frozen(Color.FromRgb(0x1E, 0x8E, 0x3E));
    private static readonly SolidColorBrush BalancedBrush = Frozen(Color.FromRgb(0x55, 0x55, 0x55));

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public required ReplayMatch Match { get; init; }
    public string Date { get; init; } = "";
    public string Map { get; init; } = "";
    public string Mode { get; init; } = "";
    public string SessionKind { get; init; } = "";
    public int PlayersCount { get; init; }
    public string MyBr { get; init; } = "";
    public string EnemyBr { get; init; } = "";
    public string BrDiff { get; init; } = "";
    public string BrDiffMax { get; init; } = "";
    public string AuthorKd { get; init; } = "";
    public string AuthorRank { get; init; } = "";
    public string Result { get; init; } = "";
    public string FileName { get; init; } = "";
    public double? BrDiffValue { get; init; }
    public double? BrDiffMaxValue { get; init; }

    public Brush BrDiffBrush => DiffBrush(BrDiffValue);
    public Brush BrDiffMaxBrush => DiffBrush(BrDiffMaxValue);

    /// <summary>Vert = downtiered (ennemis plus faibles), rouge = uptiered.</summary>
    public static Brush DiffBrush(double? diff)
    {
        if (diff is null || Math.Abs(diff.Value) < 0.05)
            return BalancedBrush;
        return diff.Value < 0 ? DownTierBrush : UpTierBrush;
    }
}

public sealed class PlayerRow
{
    public string Name { get; init; } = "";
    public string Team { get; init; } = "";
    public string Country { get; init; } = "";
    public string Squad { get; init; } = "";
    public string Crafts { get; init; } = "";
    public string MaxBr { get; init; } = "";
    public int Kills { get; init; }
    public int Deaths { get; init; }
    public int Score { get; init; }
    public string Wait { get; init; } = "";
}

public sealed class DiffBucketRow
{
    public string Label { get; init; } = "";
    public Brush LabelBrush { get; init; } = Brushes.Gray;
    public int Matches { get; init; }
    public int Wins { get; init; }
    public string WinRateText { get; init; } = "";
    public string KdText { get; init; } = "";
}

public partial class MainWindow : Window
{
    private BrDatabase _brDb = BrDatabase.LoadWithOverride();
    private List<ReplayMatch> _matches = new();
    private List<HistoryEntry> _history = new();
    private bool _updatingFilters;

    public MainWindow()
    {
        InitializeComponent();
        FolderBox.Text = DefaultReplaysFolder();
        _history = HistoryStore.Load();
        UpdateDbInfo();
        RefreshMapFilter();
        _ = CheckNewVersionAsync();
    }

    private async Task CheckNewVersionAsync()
    {
        try
        {
            var latest = await Services.NewVersionCheck.LatestAsync();
            var current = Services.NewVersionCheck.Current;
            AboutVersionInfo.Text = latest is { } l && l > current
                ? $"Version installée : {current} — ⚠️ nouvelle version disponible : v{l}. " +
                  $"Téléchargez-la sur la page des releases ou sur la branche dist du dépôt."
                : $"Version installée : {current} (à jour).";
        }
        catch (Exception)
        {
            AboutVersionInfo.Text = $"Version installée : {Services.NewVersionCheck.Current} " +
                                    "(vérification de mise à jour indisponible : pas de connexion ?)";
        }
    }

    private async void OnUpdateBr(object sender, RoutedEventArgs e)
    {
        BrUpdateButton.IsEnabled = false;
        BrUpdateInfo.Text = "Téléchargement du datamine (~35 Mo)…";
        try
        {
            var result = await Services.BrUpdateService.UpdateAsync(_brDb);
            if (result.Changed)
            {
                _brDb = BrDatabase.LoadWithOverride();
                UpdateDbInfo();
            }
            BrUpdateInfo.Text = result.Success ? result.Message : "Échec de la mise à jour.";
        }
        catch (Exception ex)
        {
            BrUpdateInfo.Text = "Échec de la mise à jour : " + ex.Message;
        }
        finally
        {
            BrUpdateButton.IsEnabled = true;
        }
    }

    private void UpdateDbInfo()
    {
        AboutDbInfo.Text = $"Base Battle Rating : {_brDb.Count} véhicules (source : datamine {_brDb.SourceVersion}). " +
                           "Une base externe « brdb.json » placée à côté de l'exécutable remplace la base intégrée.";
    }

    private static string DefaultReplaysFolder()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return Path.Combine(docs, "My Games", "WarThunder", "Replays");
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Dossier des replays War Thunder",
        };
        if (Directory.Exists(FolderBox.Text))
            dialog.InitialDirectory = FolderBox.Text;
        if (dialog.ShowDialog(this) == true)
            FolderBox.Text = dialog.FolderName;
    }

    private async void OnAnalyse(object sender, RoutedEventArgs e)
    {
        var folder = FolderBox.Text.Trim();
        if (!Directory.Exists(folder))
        {
            StatusText.Text = "Dossier introuvable : " + folder;
            return;
        }

        AnalyseButton.IsEnabled = false;
        _matches = new List<ReplayMatch>();
        MatchesGrid.ItemsSource = null;
        PlayersGrid.ItemsSource = null;
        CardsPanel.Children.Clear();

        try
        {
            var files = Directory.EnumerateFiles(folder, "*.wrpl", SearchOption.TopDirectoryOnly).ToList();
            StatusText.Text = $"Analyse de {files.Count} replay(s)…";
            var progress = new Progress<(int Done, int Total, int Errors)>(p =>
            {
                StatusText.Text = $"Analyse de {p.Total} replay(s)… {p.Done}/{p.Total}" +
                                  (p.Errors > 0 ? $" — {p.Errors} erreur(s)" : "");
            });

            var results = await Task.Run(() => ParseAll(files, _brDb, progress));
            _matches = results.OrderByDescending(m => m.StartTimeUtc).ToList();

            var newEntries = _matches
                .Select(HistoryMapper.FromMatch)
                .Where(e => e is not null)
                .Select(e => e!)
                .ToList();
            int added = 0;
            try
            {
                added = HistoryStore.MergeAndSave(_history, newEntries);
                _history = HistoryStore.Load();
            }
            catch (Exception ex)
            {
                added = -1;
                StatusText.Text = "Historique : échec d'écriture — " + ex.Message;
            }

            RefreshMapFilter();
            RefreshView();
            StatusText.Text = $"{results.Count(m => !m.IsServerReplay)} match(s) analysé(s) sur {files.Count} fichier(s)" +
                              (added >= 0 ? $" — {added} nouveau(x) match(s) ajouté(s) à l'historique ({_history.Count} au total)" : "") +
                              (results.Count(m => m.ParseError is not null) > 0
                                  ? $" — {results.Count(m => m.ParseError is not null)} fichier(s) en erreur"
                                  : "");
        }
        catch (Exception ex)
        {
            StatusText.Text = "Erreur : " + ex.Message;
        }
        finally
        {
            AnalyseButton.IsEnabled = true;
        }
    }

    private static List<ReplayMatch> ParseAll(List<string> files, BrDatabase brDb,
        IProgress<(int Done, int Total, int Errors)> progress)
    {
        var results = new List<ReplayMatch>(files.Count);
        var done = 0;
        var errors = 0;
        foreach (var file in files)
        {
            ReplayMatch match;
            try
            {
                match = ReplayParser.ParseFile(file, brDb);
            }
            catch (Exception ex)
            {
                match = new ReplayMatch
                {
                    FileName = Path.GetFileName(file),
                    FileSizeBytes = 0,
                    IsServerReplay = true,
                    ParseError = ex.Message,
                };
            }
            results.Add(match);
            done++;
            if (match.ParseError is not null)
                errors++;
            progress.Report((done, files.Count, errors));
        }
        return results;
    }

    private void ShowMatches(List<ReplayMatch> matches)
    {
        MatchesGrid.ItemsSource = matches.Select(m => new MatchRow
        {
            Match = m,
            Date = m.StartTimeUtc == default ? "" : m.StartTimeUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
            Map = string.IsNullOrEmpty(m.MapName) ? (m.ParseError is not null ? "—" : "?") : m.MapName,
            Mode = m.ParseError is not null ? "erreur" : m.Mode,
            SessionKind = m.IsServerReplay ? "replay serveur" : m.SessionKind,
            PlayersCount = m.Players.Count,
            MyBr = Fmt(m.MyLineupBr),
            EnemyBr = Fmt(m.EnemyTeamBr?.AvgMaxBr),
            BrDiff = FmtSigned(m.BrDiffAvg),
            BrDiffMax = FmtSigned(m.BrDiffMax),
            AuthorKd = FmtKd(FindAuthor(m)),
            AuthorRank = FmtRank(AuthorRank(m)),
            BrDiffValue = m.BrDiffAvg,
            BrDiffMaxValue = m.BrDiffMax,
            Result = m.ParseError is not null ? "—" : m.ResultLabel,
            FileName = m.FileName,
        }).ToList();
    }

    private static string Fmt(double? v) => v.HasValue ? v.Value.ToString("0.0") : "—";
    private static string FmtSigned(double? v) =>
        v.HasValue ? (v.Value >= 0 ? "+" : "") + v.Value.ToString("0.0") : "—";

    internal static PlayerMatchInfo? FindAuthor(ReplayMatch m) =>
        m.Players.FirstOrDefault(p => p.Id.ToString(CultureInfo.InvariantCulture) == m.AuthorUserId);

    /// <summary>Rang de l'auteur (1 = meilleur score) dans son équipe, et taille de l'équipe.</summary>
    internal static (int Rank, int Size)? AuthorRank(ReplayMatch m)
    {
        var me = FindAuthor(m);
        if (me is null)
            return null;
        var team = m.Players.Where(p => p.Team == me.Team).ToList();
        if (team.Count < 2)
            return null;
        int rank = team.OrderByDescending(p => p.Score).ToList().FindIndex(p => p.Id == me.Id) + 1;
        return rank > 0 ? (rank, team.Count) : null;
    }

    internal static string FmtRank((int Rank, int Size)? rank) =>
        rank is { } r ? $"{r.Rank}/{r.Size}" : "—";

    internal static string FmtKd(PlayerMatchInfo? p)
    {
        if (p is null || (p.Kills == 0 && p.Deaths == 0))
            return "—";
        if (p.Deaths == 0)
            return "∞";
        return ((double)p.Kills / p.Deaths).ToString("0.00");
    }

    private void ShowSummary(AggregateStats s)
    {
        CardsPanel.Children.Clear();
        AddCard("Fichiers .wrpl", s.TotalFiles.ToString());
        AddCard("Matchs analysés", s.AnalysedMatches.ToString());
        AddCard("Replays serveur", s.ServerReplays.ToString());
        AddCard("Taux de victoire", s.Wins + s.Losses > 0
            ? $"{s.WinRate * 100:0}% ({s.Wins}V/{s.Losses}D)" : "—");
        AddCard("Sans résultat", (s.AnalysedMatches - s.Wins - s.Losses).ToString());
        AddCard("Série actuelle", s.CurrentStreak > 0 ? $"{s.CurrentStreak}V"
            : s.CurrentStreak < 0 ? $"{-s.CurrentStreak}D" : "—",
            valueBrush: s.CurrentStreak > 0 ? MatchRow.WinBrush
                : s.CurrentStreak < 0 ? MatchRow.UpTierBrush : null);
        AddCard("Plus longue série V", s.LongestWinStreak.ToString(), valueBrush: MatchRow.WinBrush);
        AddCard("Plus longue série D", s.LongestLossStreak.ToString(), valueBrush: MatchRow.UpTierBrush);
        AddCard("Diff. BR moyenne", FmtSigned(s.AvgBrDiff), MatchRow.DiffBrush(s.AvgBrDiff));
        AddCard("Diff. BR max moy.", FmtSigned(s.AvgBrDiffMax), MatchRow.DiffBrush(s.AvgBrDiffMax));
        AddCard("Diff. BR max vue", FmtSigned(s.MaxBrDiffSeen), MatchRow.DiffBrush(s.MaxBrDiffSeen));
        AddCard("BR ennemi moyen", Fmt(s.AvgEnemyBr));
        AddCard("Mon BR moyen", Fmt(s.AvgMyBr));
        AddCard("Joueurs/équipe (moy.)", Fmt(s.AvgEnemyTeamSize));
        AddCard("Attente en file (moy.)", s.AvgWaitTimeSec is double w ? $"{w:0}s" : "—");
        AddCard("Mon ratio K/D", s.AuthorMatches > 0
            ? FmtKd(new PlayerMatchInfo { Name = "me", Kills = s.AuthorKills, Deaths = s.AuthorDeaths })
            : "—",
            tooltip: s.AuthorMatches > 0
                ? $"{s.AuthorKills} kills / {s.AuthorDeaths} morts sur {s.AuthorMatches} match(s) où vous êtes identifié"
                : "Aucun match où le joueur local est identifié");
        AddCard("Mes kills", s.AuthorMatches > 0 ? s.AuthorKills.ToString() : "—");
        AddCard("Mes morts", s.AuthorMatches > 0 ? s.AuthorDeaths.ToString() : "—");
        AddCard("Mes assists", s.AuthorMatches > 0 ? s.AuthorAssists.ToString() : "—");
        AddCard("Mon score (moy.)", s.AuthorMatches > 0 ? s.AuthorAvgScore.ToString("0", CultureInfo.InvariantCulture) : "—");
        AddCard("Mon score/min", s.AvgAuthorScorePerMin is double spm
            ? spm.ToString("0", CultureInfo.InvariantCulture) : "—",
            tooltip: "Score moyen rapporté à la durée du match (points par minute).");
        AddCard("Ennemis uptierés (moy.)", s.AvgEnemiesAboveMyBr is double up && s.AvgKnownEnemies is double kn
            ? $"{up:0.0} / {kn:0.0}" : "—",
            tooltip: "Ennemis au-dessus de votre BR par match (sur le total des ennemis au BR connu).");
        AddCard("Mon rang moyen", s.AvgAuthorRank is double ar
            ? $"{ar:0.0}e (top {s.AvgAuthorTopPercent * 100:0}%)"
            : "—",
            tooltip: "Rang moyen par score dans votre équipe (1er = meilleur score de l'équipe).");
        AddCard("Matchs en escouade", s.SquadMatches > 0
            ? $"{s.SquadMatches} (WR {s.SquadWinRate * 100:0}%)" : "0",
            tooltip: "Matchs où vous êtes identifié et en escouade (≥ 2 joueurs).");
        AddCard("WR en escouade", s.SquadMatches > 0
            ? $"{s.SquadWinRate * 100:0}% ({s.SquadWins}V/{s.SquadMatches - s.SquadWins}D)" : "—");
        AddCard("WR solo", s.SoloMatches > 0
            ? $"{s.SoloWinRate * 100:0}% ({s.SoloWins}V/{s.SoloMatches - s.SoloWins}D)" : "—");
        AddCard("Écart BR équipes (moy.)", Fmt(s.AvgTeamImbalance),
            tooltip: "Écart absolu moyen de BR entre l'équipe 1 et l'équipe 2 (plus c'est bas, plus les équipes sont équilibrées).");
        AddCard("Matchs déséquilibrés (≥1.0)", s.UnbalancedMatches.ToString(),
            valueBrush: s.UnbalancedMatches > 0 ? MatchRow.UpTierBrush : null,
            tooltip: "Matchs dont l'écart de BR moyen entre les deux équipes atteint 1.0 ou plus.");
        AddCard("Véhicules sans BR", s.UnknownCraftCount > 0 ? s.UnknownCraftCount.ToString() : "0",
            valueBrush: s.UnknownCraftCount > 0 ? MatchRow.UpTierBrush : null,
            tooltip: s.UnknownVehicles.Count > 0
                ? "Véhicules absents de la base BR : " + string.Join(", ", s.UnknownVehicles)
                : null);
        AddCard("Période", s.FirstMatch is DateTime f && s.LastMatch is DateTime l
            ? $"{f:dd/MM/yy} → {l:dd/MM/yy}" : "—");

        BrDiffChart.Bins = s.BrDiffHistogram;
        EnemyBrChart.Bins = s.EnemyBrHistogram;
        TeamImbalanceChart.Bins = s.TeamImbalanceHistogram;

        MapsList.Items.Clear();
        foreach (var m in s.Maps.Take(30))
        {
            var item = new ListViewItem
            {
                Content = $"{m.Map} — {m.Matches} match(s)" +
                          (m.AvgBrDiff is double d ? $", diff. BR moy. {FmtSigned(d)}" : "") +
                          (m.Kd is double kd ? $", K/D {kd:0.00} ({m.Kills}/{m.Deaths})" : "") +
                          (m.Matches > 0 && m.Matches > m.Wins || m.Wins > 0
                              ? $", WR {m.WinRate * 100:0}% ({m.Wins}V/{m.Matches - m.Wins}D)" : ""),
            };
            if (m.Matches >= 3)
            {
                if (m.WinRate < 0.3)
                    item.Foreground = MatchRow.UpTierBrush;
                else if (m.WinRate > 0.7)
                    item.Foreground = MatchRow.WinBrush;
            }
            MapsList.Items.Add(item);
        }

        ModesList.Items.Clear();
        foreach (var m in s.Modes)
        {
            ModesList.Items.Add($"{ModeLabel(m.Mode)} — {m.Matches} match(s), victoires : {m.Wins}" +
                                (m.AvgBrDiff is double d ? $", diff. BR moy. {FmtSigned(d)}" : ""));
        }

        WinRateByDiffList.ItemsSource = s.WinRateByDiff.Select(b => new DiffBucketRow
        {
            Label = b.Label,
            LabelBrush = b.Matches == 0 ? MatchRow.DiffBrush(null) : MatchRow.DiffBrush(b.MidDiff),
            Matches = b.Matches,
            Wins = b.Wins,
            WinRateText = b.Matches > 0 ? $"{b.WinRate * 100:0}% ({b.Wins}/{b.Matches})" : "—",
            KdText = b.Kd is double kd ? kd.ToString("0.00")
                : (b.Kills > 0 ? "∞" : "—"),
        }).ToList();

        KillDeathChart.Series = s.KillDeathSeries;
        KillDeathChart.LeftLabel = s.TimelineFirst is DateTime tf ? tf.ToString("dd/MM/yy") : "";
        KillDeathChart.RightLabel = s.TimelineLast is DateTime tl ? tl.ToString("dd/MM/yy") : "";

        TopPlayersList.Items.Clear();
        foreach (var p in s.TopPlayers.Take(15))
        {
            TopPlayersList.Items.Add(
                $"{(string.IsNullOrEmpty(p.ClanTag) ? "" : "[" + p.ClanTag + "] ")}{p.Name} — " +
                $"{p.Kills} kill(s) / {p.Deaths} mort(s)" +
                (p.Kd is double kd ? $", K/D {kd:0.00}" : "") +
                $", {p.Matches} match(s)");
        }

        VehiclesList.Items.Clear();
        foreach (var v in s.Vehicles.Take(15))
        {
            VehiclesList.Items.Add($"{v.Vehicle} — {v.Matches} ligne(s)" +
                                   (v.Kd is double kd ? $", K/D {kd:0.00} ({v.Kills}/{v.Deaths})" : "") +
                                   $", score moy. {v.AvgScore:0}");
        }

        ByHourList.Items.Clear();
        foreach (var h in s.ByHour.Where(h => h.Matches > 0))
        {
            ByHourList.Items.Add(
                $"{h.Hour:00}h — {h.Matches} match(s), WR {h.WinRate * 100:0}% ({h.Wins}V/{h.Matches - h.Wins}D)");
        }

        ByDayList.Items.Clear();
        string[] dayNames = { "Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi", "Dimanche" };
        foreach (var d in s.ByDay)
        {
            ByDayList.Items.Add(
                $"{dayNames[((int)d.Day + 6) % 7]} — {d.Matches} match(s), WR {d.WinRate * 100:0}% ({d.Wins}V/{d.Matches - d.Wins}D)");
        }

        ByNationsList.Items.Clear();
        foreach (var g in s.MyNations.Take(12))
        {
            ByNationsList.Items.Add($"{g.Name} — {g.Matches} ligne(s)" +
                                    (g.Kd is double kd ? $", K/D {kd:0.00} ({g.Kills}/{g.Deaths})" : ""));
        }

        ByClassesList.Items.Clear();
        foreach (var g in s.MyClasses.Take(12))
        {
            ByClassesList.Items.Add($"{g.Name} — {g.Matches} ligne(s)" +
                                    (g.Kd is double kd ? $", K/D {kd:0.00} ({g.Kills}/{g.Deaths})" : ""));
        }

        static string ModeLabel(string mode) => mode switch
        {
            "arcade" => "Arcade",
            "realistic" => "Réaliste",
            "hardcore" => "Simulation",
            _ => mode,
        };
    }

    private void RefreshMapFilter()
    {
        _updatingFilters = true;
        var selected = MapBox.SelectedItem is ComboBoxItem mi ? mi.Content?.ToString() : null;
        MapBox.Items.Clear();
        MapBox.Items.Add(new ComboBoxItem { Content = "Toutes", IsSelected = selected is null or "Toutes" });
        var maps = (SourceBox?.SelectedIndex == 1
                ? _history.Select(e => e.MapName)
                : _matches.Select(m => m.MapName))
            .Where(s => !string.IsNullOrEmpty(s) && s != "?")
            .Distinct()
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase);
        foreach (var map in maps)
        {
            MapBox.Items.Add(new ComboBoxItem
            {
                Content = map,
                IsSelected = string.Equals(selected, map, StringComparison.OrdinalIgnoreCase),
            });
        }
        _updatingFilters = false;
    }

    private void OnFilterChanged(object sender, RoutedEventArgs e)
    {
        if (_updatingFilters || SourceBox is null || MapBox is null)
            return;
        if (sender is DatePicker && PresetBox is { SelectedIndex: > 0 })
        {
            _updatingFilters = true;
            PresetBox.SelectedIndex = 0;
            _updatingFilters = false;
        }
        RefreshMapFilter();
        RefreshView();
    }

    private void OnPresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingFilters || PresetBox is null || FromPicker is null)
            return;
        var tag = (PresetBox.SelectedItem as ComboBoxItem)?.Tag as string;
        var today = DateTime.Today;
        _updatingFilters = true;
        switch (tag)
        {
            case "7d":
                FromPicker.SelectedDate = today.AddDays(-6);
                ToPicker.SelectedDate = today;
                break;
            case "30d":
                FromPicker.SelectedDate = today.AddDays(-29);
                ToPicker.SelectedDate = today;
                break;
            case "month":
                FromPicker.SelectedDate = new DateTime(today.Year, today.Month, 1);
                ToPicker.SelectedDate = today;
                break;
            case "lastmonth":
                var first = new DateTime(today.Year, today.Month, 1);
                FromPicker.SelectedDate = first.AddMonths(-1);
                ToPicker.SelectedDate = first.AddDays(-1);
                break;
            default:
                FromPicker.SelectedDate = null;
                ToPicker.SelectedDate = null;
                break;
        }
        _updatingFilters = false;
        RefreshView();
    }

    private void OnClearHistory(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this,
            "Effacer tout l'historique des matchs ? Cette action est irréversible.",
            "Effacer l'historique", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes)
            return;
        try
        {
            HistoryStore.Clear();
            _history = new List<HistoryEntry>();
            RefreshMapFilter();
            RefreshView();
            StatusText.Text = "Historique effacé.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Échec de la suppression : " + ex.Message;
        }
    }

    private bool PassFilters(DateTime startUtc, string mode, string map)
    {
        if (FromPicker.SelectedDate is DateTime from && startUtc.ToLocalTime().Date < from.Date)
            return false;
        if (ToPicker.SelectedDate is DateTime to && startUtc.ToLocalTime().Date > to.Date)
            return false;
        if ((ModeBox.SelectedItem as ComboBoxItem)?.Tag is string tag &&
            !string.IsNullOrEmpty(tag) && !string.Equals(mode, tag, StringComparison.OrdinalIgnoreCase))
            return false;
        if (MapBox.SelectedItem is ComboBoxItem mi && mi.Content is string c &&
            c != "Toutes" && !string.Equals(map, c, StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    private List<ReplayMatch> ApplyMatchFilters(IEnumerable<ReplayMatch> matches) =>
        matches.Where(m => PassFilters(m.StartTimeUtc, m.Mode, m.MapName)).ToList();

    private List<HistoryEntry> ApplyEntryFilters(IEnumerable<HistoryEntry> entries) =>
        entries.Where(e => PassFilters(e.StartTimeUtc, e.Mode, e.MapName)).ToList();

    /// <summary>Recalcule la vue courante (source + filtres) : grille et statistiques.</summary>
    private void RefreshView()
    {
        if (SourceBox is null || MapBox is null)
            return;

        if (SourceBox.SelectedIndex == 1)
        {
            var entries = ApplyEntryFilters(_history);
            ShowHistorySummary(HistoryStats.Compute(entries), entries.Count);
            MatchesGrid.ItemsSource = null;
            PlayersGrid.ItemsSource = null;
            MatchDetails.Text = "";
            TeamSummary.Text = $"Historique : {entries.Count} match(s) affiché(s) sur {_history.Count} " +
                               "(statistiques du joueur local uniquement).";
            return;
        }

        var filteredMatches = ApplyMatchFilters(_matches);
        ShowMatches(filteredMatches);
        ShowSummary(StatsEngine.Compute(filteredMatches));
        if (filteredMatches.Count < _matches.Count)
            TeamSummary.Text = "";
    }

    private void ShowHistorySummary(HistoryAggregate s, int shownCount)
    {
        CardsPanel.Children.Clear();
        AddCard("Matchs (historique)", s.Total.ToString());
        AddCard("Taux de victoire", s.WithResult > 0
            ? $"{s.WinRate * 100:0}% ({s.Wins}V/{s.Losses}D)" : "—");
        AddCard("Sans résultat", (s.Total - s.WithResult).ToString());
        AddCard("Série actuelle", s.CurrentStreak > 0 ? $"{s.CurrentStreak}V"
            : s.CurrentStreak < 0 ? $"{-s.CurrentStreak}D" : "—",
            valueBrush: s.CurrentStreak > 0 ? MatchRow.WinBrush
                : s.CurrentStreak < 0 ? MatchRow.UpTierBrush : null);
        AddCard("Plus longue série V", s.LongestWinStreak.ToString(), valueBrush: MatchRow.WinBrush);
        AddCard("Plus longue série D", s.LongestLossStreak.ToString(), valueBrush: MatchRow.UpTierBrush);
        AddCard("Diff. BR moyenne", FmtSigned(s.AvgBrDiff), MatchRow.DiffBrush(s.AvgBrDiff));
        AddCard("Diff. BR max moy.", FmtSigned(s.AvgBrDiffMax), MatchRow.DiffBrush(s.AvgBrDiffMax));
        AddCard("Diff. BR max vue", FmtSigned(s.MaxBrDiffSeen), MatchRow.DiffBrush(s.MaxBrDiffSeen));
        AddCard("BR ennemi moyen", Fmt(s.AvgEnemyBr));
        AddCard("Mon BR moyen", Fmt(s.AvgMyBr));
        AddCard("Mon ratio K/D", FmtKd(new PlayerMatchInfo { Name = "me", Kills = s.Kills, Deaths = s.Deaths }),
            tooltip: $"{s.Kills} kills / {s.Deaths} morts sur {s.Total} match(s) d'historique");
        AddCard("Mes kills", s.Kills.ToString());
        AddCard("Mes morts", s.Deaths.ToString());
        AddCard("Mes assists", s.Assists.ToString());
        AddCard("Mon score (moy.)", s.AvgScore is double sc ? sc.ToString("0") : "—");
        AddCard("Mon score/min", s.AvgScorePerMin is double spm ? spm.ToString("0") : "—");
        AddCard("Ennemis uptierés (moy.)", s.AvgEnemiesAbove is double up && s.AvgKnownEnemies is double kn
            ? $"{up:0.0} / {kn:0.0}" : "—",
            tooltip: "Ennemis au-dessus de votre BR par match (sur le total des ennemis au BR connu).");
        AddCard("Mon rang moyen", s.AvgRank is double ar
            ? $"{ar:0.0}e (top {s.AvgTopPercent * 100:0}%)"
            : "—",
            tooltip: "Rang moyen par score dans votre équipe (1er = meilleur score de l'équipe).");
        AddCard("Matchs en escouade", s.SquadMatches > 0
            ? $"{s.SquadMatches} (WR {s.SquadWinRate * 100:0}%)" : "0");
        AddCard("WR en escouade", s.SquadMatches > 0
            ? $"{s.SquadWinRate * 100:0}% ({s.SquadWins}V/{s.SquadMatches - s.SquadWins}D)" : "—");
        AddCard("WR solo", s.SoloMatches > 0
            ? $"{s.SoloWinRate * 100:0}% ({s.SoloWins}V/{s.SoloMatches - s.SoloWins}D)" : "—");
        AddCard("Attente en file (moy.)", s.AvgWaitTimeSec is double w ? $"{w:0}s" : "—");
        AddCard("Période", s.FirstMatch is DateTime f && s.LastMatch is DateTime l
            ? $"{f:dd/MM/yy} → {l:dd/MM/yy}" : "—");

        BrDiffChart.Bins = s.BrDiffHistogram;
        EnemyBrChart.Bins = s.EnemyBrHistogram;
        KillDeathChart.Series = s.KillDeathSeries;
        KillDeathChart.LeftLabel = s.FirstMatch is DateTime tf ? tf.ToString("dd/MM/yy") : "";
        KillDeathChart.RightLabel = s.LastMatch is DateTime tl ? tl.ToString("dd/MM/yy") : "";

        MapsList.Items.Clear();
        foreach (var m in s.Maps.Take(30))
        {
            var item = new ListViewItem
            {
                Content = $"{m.Map} — {m.Matches} match(s)" +
                          (m.AvgBrDiff is double d ? $", diff. BR moy. {FmtSigned(d)}" : "") +
                          (m.Kd is double kd ? $", K/D {kd:0.00} ({m.Kills}/{m.Deaths})" : "") +
                          (m.Matches > 0 && (m.Matches > m.Wins || m.Wins > 0)
                              ? $", WR {m.WinRate * 100:0}% ({m.Wins}V/{m.Matches - m.Wins}D)" : ""),
            };
            if (m.Matches >= 3)
            {
                if (m.WinRate < 0.3)
                    item.Foreground = MatchRow.UpTierBrush;
                else if (m.WinRate > 0.7)
                    item.Foreground = MatchRow.WinBrush;
            }
            MapsList.Items.Add(item);
        }

        ModesList.Items.Clear();
        foreach (var m in s.Modes)
        {
            ModesList.Items.Add($"{ModeLabelOf(m.Mode)} — {m.Matches} match(s), victoires : {m.Wins}" +
                                (m.AvgBrDiff is double d ? $", diff. BR moy. {FmtSigned(d)}" : ""));
        }

        WinRateByDiffList.ItemsSource = s.WinRateByDiff.Select(b => new DiffBucketRow
        {
            Label = b.Label,
            LabelBrush = b.Matches == 0 ? MatchRow.DiffBrush(null) : MatchRow.DiffBrush(b.MidDiff),
            Matches = b.Matches,
            Wins = b.Wins,
            WinRateText = b.Matches > 0 ? $"{b.WinRate * 100:0}% ({b.Wins}/{b.Matches})" : "—",
            KdText = b.Kd is double kd ? kd.ToString("0.00")
                : (b.Kills > 0 ? "∞" : "—"),
        }).ToList();

        TopPlayersList.Items.Clear();
        TopPlayersList.Items.Add("(historique : disponible en source « Dossier analysé »)");
        VehiclesList.Items.Clear();
        VehiclesList.Items.Add("(historique : disponible en source « Dossier analysé »)");

        ByHourList.Items.Clear();
        foreach (var h in s.ByHour.Where(h => h.Matches > 0))
        {
            ByHourList.Items.Add(
                $"{h.Hour:00}h — {h.Matches} match(s), WR {h.WinRate * 100:0}% ({h.Wins}V/{h.Matches - h.Wins}D)");
        }

        ByDayList.Items.Clear();
        string[] dayNames = { "Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi", "Dimanche" };
        foreach (var d in s.ByDay)
        {
            ByDayList.Items.Add(
                $"{dayNames[((int)d.Day + 6) % 7]} — {d.Matches} match(s), WR {d.WinRate * 100:0}% ({d.Wins}V/{d.Matches - d.Wins}D)");
        }

        ByNationsList.Items.Clear();
        foreach (var g in s.Nations.Take(12))
        {
            ByNationsList.Items.Add($"{g.Name} — {g.Matches} ligne(s)" +
                                    (g.Kd is double kd ? $", K/D {kd:0.00} ({g.Kills}/{g.Deaths})" : ""));
        }

        ByClassesList.Items.Clear();
        foreach (var g in s.Classes.Take(12))
        {
            ByClassesList.Items.Add($"{g.Name} — {g.Matches} ligne(s)" +
                                    (g.Kd is double kd ? $", K/D {kd:0.00} ({g.Kills}/{g.Deaths})" : ""));
        }

        static string ModeLabelOf(string mode) => mode switch
        {
            "arcade" => "Arcade",
            "realistic" => "Réaliste",
            "hardcore" => "Simulation",
            _ => mode,
        };
    }

    private void AddCard(string title, string value, Brush? valueBrush = null, string? tooltip = null)    {
        var valueBlock = new TextBlock
        {
            Text = value,
            Style = (Style)FindResource("CardValue"),
            TextWrapping = TextWrapping.Wrap,
        };
        if (valueBrush is not null)
            valueBlock.Foreground = valueBrush;
        var border = new Border
        {
            Style = (Style)FindResource("CardBorder"),
            MinWidth = 200,
            ToolTip = tooltip,
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = title, Style = (Style)FindResource("CardTitle") },
                    valueBlock,
                },
            },
        };
        CardsPanel.Children.Add(border);
    }

    private void OnMatchSelected(object sender, SelectionChangedEventArgs e)
    {
        if (MatchesGrid.SelectedItem is not MatchRow row || row.Match is null)
            return;
        var m = row.Match;

        TeamSummary.Text = m.LocalTeam is int lt
            ? $"Mon équipe ({lt}) : BR max {Fmt(m.MyTeamBr?.MaxBr)}, moyen {Fmt(m.MyTeamBr?.AvgMaxBr)}   |   " +
              $"Ennemis : BR max {Fmt(m.EnemyTeamBr?.MaxBr)}, moyen {Fmt(m.EnemyTeamBr?.AvgMaxBr)}"
            : "Joueur local introuvable dans ce replay — statistiques BR par équipe non disponibles.";

        PlayersGrid.ItemsSource = m.Players
            .OrderBy(p => p.Team).ThenByDescending(p => p.Score)
            .Select(p => new PlayerRow
            {
                Name = string.IsNullOrEmpty(p.ClanTag) ? p.Name : $"{p.ClanTag} {p.Name}",
                Team = p.Team.ToString(),
                Country = p.Country,
                Squad = p.SquadId != 0 ? p.SquadId.ToString() : "",
                Crafts = string.Join(", ", p.Crafts.Select(c =>
                    c.Br is double br ? $"{c.Name} ({br:0.0})" : c.Name)),
                MaxBr = Fmt(p.MaxBr),
                Kills = p.Kills,
                Deaths = p.Deaths,
                Score = p.Score,
                Wait = p.WaitTimeSec > 0 ? p.WaitTimeSec.ToString("0", CultureInfo.InvariantCulture) : "",
            })
            .ToList();

        MatchDetails.Text = BuildDetails(m);
    }

    private static string AuthorLine(ReplayMatch m)
    {
        var me = FindAuthor(m);
        if (me is null)
            return "Mon score        : joueur local non identifié";
        var rank = AuthorRank(m) is { } r ? $" — rang {r.Rank}/{r.Size} de l'équipe" : "";
        var spm = m.TimePlayedSec > 0
            ? $", {me.Score * 60.0 / m.TimePlayedSec:0} score/min" : "";
        return $"Mon score        : {me.Kills} kill(s), {me.Deaths} mort(s), {me.Assists} assist(s), " +
               $"score {me.Score}{spm} — K/D {FmtKd(me)}{rank}";
    }

    private static string BuildDetails(ReplayMatch m)
    {
        var lines = new List<string>
        {
            $"Fichier          : {m.FileName}",
            $"Version replay   : {m.ReplayVersion}",
            $"Date (UTC)       : {(m.StartTimeUtc == default ? "?" : m.StartTimeUtc.ToString("dd/MM/yyyy HH:mm:ss"))}",
            $"Carte            : {m.MapName} ({m.Level})",
            $"Mission          : {m.MissionPath}",
            $"Type de bataille : {m.BattleType} / {m.BattleClass}",
            $"Mode             : {m.Mode} — {m.SessionKind}",
            $"Météo            : {m.Environment}, {m.Visibility}",
            $"Véhicules permis : tanks={m.TanksAllowed}, avions={m.PlanesAllowed}, hélicos={m.HelicoptersAllowed}, navires={m.ShipsAllowed}",
            $"Limite           : {m.TimeLimitMin} min, {m.ScoreLimit} points",
            $"Durée jouée      : {m.TimePlayedSec:0}s",
            $"Auteur du replay : {m.AuthorName} ({m.AuthorUserId})",
            $"Résultat         : {m.ResultLabel} ({m.StatusRaw})",
            $"Joueurs          : {m.Players.Count} (équipe 1 : {m.Team1Count}, équipe 2 : {m.Team2Count})",
            AuthorLine(m),
            $"Mon BR (ligne)   : {Fmt(m.MyLineupBr)}",
            $"BR ennemi moyen  : {Fmt(m.EnemyTeamBr?.AvgMaxBr)} — max {Fmt(m.EnemyTeamBr?.MaxBr)}, min {Fmt(m.EnemyTeamBr?.MinBr)}",
            $"Différence BR    : moy. {FmtSigned(m.BrDiffAvg)}, max {FmtSigned(m.BrDiffMax)}",
            "",
            "Joueurs :",
        };
        var t1 = ReplayParser.ComputeTeamBr(m.Players, 1);
        var t2 = ReplayParser.ComputeTeamBr(m.Players, 2);
        if (t1.AvgMaxBr is double a1 && t2.AvgMaxBr is double a2)
            lines.Insert(lines.Count - 3,
                $"Écart BR équipes : {(a1 - a2).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)} " +
                $"(éq. 1 moy. {Fmt(a1)} vs éq. 2 moy. {Fmt(a2)})");
        var me = FindAuthor(m);
        if (me is { SquadId: var sq } && sq != 0)
            lines.Insert(lines.Count - 4,
                $"Mon escouade     : {m.Players.Count(p => p.Team == me.Team && p.SquadId == sq)} joueur(s) (id {sq})");
        if (m.MyLineupBr is double myBr && m.LocalTeam is int lt)
        {
            int above = m.Players.Count(p => p.Team != lt && p.MaxBr is double b && b > myBr + 0.05);
            int known = m.Players.Count(p => p.Team != lt && p.MaxBr.HasValue);
            lines.Insert(lines.Count - 2,
                $"Ennemis uptierés : {above} / {known} (BR au-dessus du vôtre)");
        }
        var unknown = m.Players.SelectMany(p => p.Crafts)
            .Where(c => !c.Br.HasValue)
            .Select(c => c.Name)
            .Distinct()
            .ToList();
        if (unknown.Count > 0)
            lines.Insert(lines.Count - 2,
                $"BR inconnus      : {string.Join(", ", unknown)} (absents de la base)");
        foreach (var p in m.Players.OrderBy(p => p.Team).ThenBy(p => p.Name))
        {
            var crafts = string.Join(", ", p.Crafts.Select(c => c.Br is double br ? $"{c.Name}({br:0.0})" : c.Name));
            lines.Add($"  [{p.Team}] {(string.IsNullOrEmpty(p.ClanTag) ? "" : p.ClanTag + " ")}{p.Name} " +
                      $"({p.Country}, BR max {Fmt(p.MaxBr)}) : {crafts}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private void OnExportCsv(object sender, RoutedEventArgs e)
    {
        if (_matches.Count == 0)
        {
            StatusText.Text = "Rien à exporter : lancez d'abord une analyse.";
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = "Exporter les statistiques en CSV",
            Filter = "Fichier CSV (*.csv)|*.csv",
            FileName = "wt-replays-stats.csv",
        };
        if (dialog.ShowDialog(this) != true)
            return;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("date;carte;mode;type;joueurs;mon_br;br_ennemi_moy;diff_moy;diff_max;mes_kills;mes_morts;mon_kd;resultat;fichier");
        foreach (var m in _matches)
        {
            var me = FindAuthor(m);
            sb.Append(m.StartTimeUtc == default ? "" : m.StartTimeUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm")).Append(';');
            sb.Append(Escape(m.MapName)).Append(';');
            sb.Append(m.Mode).Append(';');
            sb.Append(Escape(m.SessionKind)).Append(';');
            sb.Append(m.Players.Count).Append(';');
            sb.Append(CsvNum(m.MyLineupBr)).Append(';');
            sb.Append(CsvNum(m.EnemyTeamBr?.AvgMaxBr)).Append(';');
            sb.Append(CsvNum(m.BrDiffAvg)).Append(';');
            sb.Append(CsvNum(m.BrDiffMax)).Append(';');
            sb.Append(me?.Kills.ToString() ?? "").Append(';');
            sb.Append(me?.Deaths.ToString() ?? "").Append(';');
            sb.Append(me is null ? "" : FmtKd(me).Replace("∞", "inf")).Append(';');
            sb.Append(m.ResultLabel).Append(';');
            sb.AppendLine(Escape(m.FileName));
        }
        File.WriteAllText(dialog.FileName, sb.ToString(), System.Text.Encoding.UTF8);
        StatusText.Text = "Exporté : " + dialog.FileName;

        static string Escape(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        static string CsvNum(double? v) =>
            v.HasValue ? v.Value.ToString("0.0") : "";
    }
}
