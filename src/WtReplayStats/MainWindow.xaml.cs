using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using WtReplayStats.Localization;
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
    private bool _languageReady;

    public MainWindow()
    {
        InitializeComponent();
        _languageReady = true;
        ApplyLanguage();
        foreach (var item in LanguageBox.Items.OfType<ComboBoxItem>())
        {
            if ((string?)item.Tag == L.Current)
                item.IsSelected = true;
        }
        FolderBox.Text = DefaultReplaysFolder();
        _history = HistoryStore.Load();
        UpdateDbInfo();
        RefreshMapFilter();
        _ = CheckNewVersionAsync();
    }

    private void ApplyLanguage()
    {
        Title = L.T("app_title");
        BrowseButton.Content = L.T("btn_browse");
        AnalyseButton.Content = L.T("btn_analyse");
        ExportButton.Content = L.T("btn_export");
        ClearHistoryButton.Content = L.T("btn_clear_history");
        BrUpdateButton.Content = L.T("btn_update_br");
        SummaryTab.Header = L.T("tab_summary");
        MatchesTab.Header = L.T("tab_matches");
        DetailsTab.Header = L.T("tab_details");
        AboutTab.Header = L.T("tab_about");

        SourceLabel.Text = L.T("filter_source");
        PresetLabel.Text = L.T("filter_period");
        FromLabel.Text = L.T("filter_from");
        ToLabel.Text = L.T("filter_to");
        ModeLabel.Text = L.T("filter_mode");
        MapLabel.Text = L.T("filter_map");
        LanguageLabel.Text = L.T("lang_label");
        ApplyFilterCombos();

        BrDiffTitle.Text = L.T("chart_brdiff");
        EnemyBrTitle.Text = L.T("chart_enemy_br");
        ImbalanceTitle.Text = L.T("chart_imbalance");
        MapsTitle.Text = L.T("list_maps");
        ModesTitle.Text = L.T("list_modes");
        WinRateByDiffTitle.Text = L.T("list_winrate_by_diff");
        KillDeathTitle.Text = L.T("list_killdeath");
        BrOverTimeTitle.Text = L.T("chart_br_time");
        DailyTitle.Text = L.T("chart_daily_fmt", HistoryStats.DailyMaxDays);
        RollingWrTitle.Text = L.T("chart_roll_wr_fmt", HistoryStats.RollingWindow);
        RollingKdTitle.Text = L.T("chart_roll_kd_fmt", HistoryStats.RollingWindow);
        RollingBrDiffTitle.Text = L.T("chart_roll_brdiff_fmt", HistoryStats.RollingWindow);
        TopPlayersTitle.Text = L.T("list_top_players");
        VehiclesTitle.Text = L.T("list_vehicles");
        ByHourTitle.Text = L.T("list_by_hour");
        ByDayTitle.Text = L.T("list_by_day");
        NationsTitle.Text = L.T("list_by_nations");
        ClassesTitle.Text = L.T("list_by_classes");

        var matchHeaders = new[]
        {
            "col_date", "col_map", "col_mode", "col_type", "col_players", "col_my_br",
            "col_enemy_br_avg", "col_diff_avg", "col_diff_max", "col_result",
            "col_my_kd", "col_my_rank", "col_file",
        };
        for (int i = 0; i < matchHeaders.Length && i < MatchesGrid.Columns.Count; i++)
            MatchesGrid.Columns[i].Header = L.T(matchHeaders[i]);

        var playerHeaders = new[]
        {
            "col_player", "col_team", "col_country", "col_squad", "col_crafts",
            "col_br_max", "col_kills", "col_deaths", "col_score", "col_wait",
        };
        for (int i = 0; i < playerHeaders.Length && i < PlayersGrid.Columns.Count; i++)
            PlayersGrid.Columns[i].Header = L.T(playerHeaders[i]);

        var wrView = (System.Windows.Controls.GridView)WinRateByDiffList.View;
        var wrHeaders = new[] { "col_bucket", "col_matches", "col_wins", "col_winrate", "col_kd" };
        for (int i = 0; i < wrHeaders.Length && i < wrView.Columns.Count; i++)
            wrView.Columns[i].Header = L.T(wrHeaders[i]);

        AboutIntro.Text = L.T("about_intro");
        AboutHowTitle.Text = L.T("about_how_title");
        AboutHow.Text = L.T("about_how");
        AboutNotesTitle.Text = L.T("about_notes_title");
        AboutNotes.Text = L.T("about_notes");
        UpdateDbInfo();
    }

    private void ApplyFilterCombos()
    {
        void SetItems(ComboBox box, string[] keys)
        {
            for (int i = 0; i < box.Items.Count && i < keys.Length; i++)
                if (box.Items[i] is ComboBoxItem item)
                    item.Content = L.T(keys[i]);
        }
        SetItems(SourceBox, new[] { "source_folder", "source_history" });
        SetItems(PresetBox, new[] { "preset_custom", "preset_7d", "preset_30d", "preset_month", "preset_lastmonth" });
        SetItems(ModeBox, new[] { "filter_all_modes", "mode_arcade", "mode_realistic", "mode_hardcore" });
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_languageReady || LanguageBox.SelectedItem is not ComboBoxItem item || item.Tag is not string code)
            return;
        if (code == L.Current)
            return;
        L.SetLanguage(code);
        ApplyLanguage();
        RefreshView();
        TeamSummary.Text = "";
        BrUpdateInfo.Text = "";
        _ = CheckNewVersionAsync();
    }

    private async Task CheckNewVersionAsync()
    {
        try
        {
            var latest = await Services.NewVersionCheck.LatestAsync();
            var current = Services.NewVersionCheck.Current;
            AboutVersionInfo.Text = latest is { } l && l > current
                ? L.T("version_new_fmt", current, l)
                : L.T("version_ok_fmt", current);
        }
        catch (Exception)
        {
            AboutVersionInfo.Text = L.T("version_ok_fmt", Services.NewVersionCheck.Current) +
                                    " " + L.T("version_check_fail");
        }
    }

    private async void OnUpdateBr(object sender, RoutedEventArgs e)
    {
        BrUpdateButton.IsEnabled = false;
        BrUpdateInfo.Text = L.T("br_update_downloading");
        try
        {
            var result = await Services.BrUpdateService.UpdateAsync(_brDb);
            if (result.Changed)
            {
                _brDb = BrDatabase.LoadWithOverride();
                UpdateDbInfo();
            }
            BrUpdateInfo.Text = result.Success ? L.BrUpdateMessage(result.Message) : L.T("br_update_fail");
        }
        catch (Exception ex)
        {
            BrUpdateInfo.Text = L.T("br_update_fail2") + ex.Message;
        }
        finally
        {
            BrUpdateButton.IsEnabled = true;
        }
    }

    private void UpdateDbInfo()
    {
        AboutDbInfo.Text = L.T("about_db_fmt", _brDb.Count, _brDb.SourceVersion);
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
            Title = L.T("dialog_browse_title"),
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
            StatusText.Text = L.T("status_folder_missing") + folder;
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
            StatusText.Text = L.T("status_analyzing_fmt", files.Count);
            var progress = new Progress<(int Done, int Total, int Errors)>(p =>
            {
                StatusText.Text = L.T("status_progress_fmt", p.Done, p.Total) +
                                  (p.Errors > 0 ? L.T("status_errors_suffix", p.Errors) : "");
            });

            var results = await Task.Run(() => ParseAll(files, _brDb, progress));
            _matches = results.OrderByDescending(m => m.StartTimeUtc).ToList();

            var newEntries = _matches
                .Select(HistoryMapper.FromMatch)
                .Where(en => en is not null)
                .Select(en => en!)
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
                StatusText.Text = L.T("status_history_write_fail") + ex.Message;
            }

            RefreshMapFilter();
            RefreshView();
            StatusText.Text = L.T("status_analyzed_fmt", results.Count(m => !m.IsServerReplay), files.Count) +
                              (added >= 0
                                  ? L.T("status_added_fmt", added, _history.Count)
                                  : "") +
                              (results.Count(m => m.ParseError is not null) > 0
                                  ? L.T("status_files_error_fmt", results.Count(m => m.ParseError is not null))
                                  : "");
        }
        catch (Exception ex)
        {
            StatusText.Text = L.T("status_error") + ex.Message;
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
            Mode = m.ParseError is not null ? L.T("parse_error") : m.Mode,
            SessionKind = m.IsServerReplay ? L.T("replay_server") : L.SessionName(m.SessionKind),
            PlayersCount = m.Players.Count,
            MyBr = Fmt(m.MyLineupBr),
            EnemyBr = Fmt(m.EnemyTeamBr?.AvgMaxBr),
            BrDiff = FmtSigned(m.BrDiffAvg),
            BrDiffMax = FmtSigned(m.BrDiffMax),
            AuthorKd = FmtKd(FindAuthor(m)),
            AuthorRank = FmtRank(AuthorRank(m)),
            BrDiffValue = m.BrDiffAvg,
            BrDiffMaxValue = m.BrDiffMax,
            Result = m.ParseError is not null ? "—" : L.Result(m.StatusRaw),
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

    private static string WrText(double? winRate, int wins, int matches) =>
        $"{(winRate ?? 0) * 100:0}% ({wins}{L.T("letter_win")}/{matches - wins}{L.T("letter_loss")})";

    private void ShowSummary(AggregateStats s)
    {
        CardsPanel.Children.Clear();
        AddCard(L.T("card_files"), s.TotalFiles.ToString());
        AddCard(L.T("card_matches"), s.AnalysedMatches.ToString());
        AddCard(L.T("card_server"), s.ServerReplays.ToString());
        AddCard(L.T("card_winrate"), s.Wins + s.Losses > 0
            ? $"{s.WinRate * 100:0}% ({s.Wins}{L.T("letter_win")}/{s.Losses}{L.T("letter_loss")})" : "—");
        AddCard(L.T("card_noresult"), (s.AnalysedMatches - s.Wins - s.Losses).ToString());
        AddCard(L.T("card_streak_cur"), s.CurrentStreak > 0 ? $"{s.CurrentStreak}{L.T("letter_win")}"
            : s.CurrentStreak < 0 ? $"{-s.CurrentStreak}{L.T("letter_loss")}" : "—",
            valueBrush: s.CurrentStreak > 0 ? MatchRow.WinBrush
                : s.CurrentStreak < 0 ? MatchRow.UpTierBrush : null);
        AddCard(L.T("card_streak_w"), s.LongestWinStreak.ToString(), valueBrush: MatchRow.WinBrush);
        AddCard(L.T("card_streak_l"), s.LongestLossStreak.ToString(), valueBrush: MatchRow.UpTierBrush);
        AddCard(L.T("card_diff_avg"), FmtSigned(s.AvgBrDiff), MatchRow.DiffBrush(s.AvgBrDiff));
        AddCard(L.T("card_diff_maxavg"), FmtSigned(s.AvgBrDiffMax), MatchRow.DiffBrush(s.AvgBrDiffMax));
        AddCard(L.T("card_diff_maxseen"), FmtSigned(s.MaxBrDiffSeen), MatchRow.DiffBrush(s.MaxBrDiffSeen));
        AddCard(L.T("card_enemy_br"), Fmt(s.AvgEnemyBr));
        AddCard(L.T("card_my_br"), Fmt(s.AvgMyBr));
        AddCard(L.T("card_players_team"), Fmt(s.AvgEnemyTeamSize));
        AddCard(L.T("card_wait"), s.AvgWaitTimeSec is double w ? $"{w:0}s" : "—");
        AddCard(L.T("card_kd"), s.AuthorMatches > 0
            ? FmtKd(new PlayerMatchInfo { Name = "me", Kills = s.AuthorKills, Deaths = s.AuthorDeaths })
            : "—",
            tooltip: s.AuthorMatches > 0
                ? L.T("tooltip_kd_fmt", s.AuthorKills, s.AuthorDeaths, s.AuthorMatches)
                : L.T("tooltip_no_match"));
        AddCard(L.T("card_kills"), s.AuthorMatches > 0 ? s.AuthorKills.ToString() : "—");
        AddCard(L.T("card_deaths"), s.AuthorMatches > 0 ? s.AuthorDeaths.ToString() : "—");
        AddCard(L.T("card_assists"), s.AuthorMatches > 0 ? s.AuthorAssists.ToString() : "—");
        AddCard(L.T("card_score_avg"), s.AuthorMatches > 0 ? s.AuthorAvgScore.ToString("0", CultureInfo.InvariantCulture) : "—");
        AddCard(L.T("card_score_min"), s.AvgAuthorScorePerMin is double spm
            ? spm.ToString("0", CultureInfo.InvariantCulture) : "—",
            tooltip: L.T("tooltip_score_min"));
        AddCard(L.T("card_enemies_up"), s.AvgEnemiesAboveMyBr is double up && s.AvgKnownEnemies is double kn
            ? $"{up:0.0} / {kn:0.0}" : "—",
            tooltip: L.T("tooltip_enemies_up"));
        AddCard(L.T("card_rank_avg"), s.AvgAuthorRank is double ar
            ? $"{ar:0.0}{L.T("rank_suffix")} (top {s.AvgAuthorTopPercent * 100:0}%)"
            : "—",
            tooltip: L.T("tooltip_rank"));
        AddCard(L.T("card_squad_matches"), s.SquadMatches > 0
            ? $"{s.SquadMatches} (WR {s.SquadWinRate * 100:0}%)" : "0",
            tooltip: L.T("tooltip_squad"));
        AddCard(L.T("card_wr_squad"), s.SquadMatches > 0
            ? WrText(s.SquadWinRate, s.SquadWins, s.SquadMatches) : "—");
        AddCard(L.T("card_wr_solo"), s.SoloMatches > 0
            ? WrText(s.SoloWinRate, s.SoloWins, s.SoloMatches) : "—");
        AddCard(L.T("card_imbalance_avg"), Fmt(s.AvgTeamImbalance),
            tooltip: L.T("tooltip_imbalance"));
        AddCard(L.T("card_imbalanced"), s.UnbalancedMatches.ToString(),
            valueBrush: s.UnbalancedMatches > 0 ? MatchRow.UpTierBrush : null,
            tooltip: L.T("tooltip_unbalanced"));
        AddCard(L.T("card_unknown_br"), s.UnknownCraftCount > 0 ? s.UnknownCraftCount.ToString() : "0",
            valueBrush: s.UnknownCraftCount > 0 ? MatchRow.UpTierBrush : null,
            tooltip: s.UnknownVehicles.Count > 0
                ? L.T("tooltip_unknown") + string.Join(", ", s.UnknownVehicles)
                : null);
        AddCard(L.T("card_period"), s.FirstMatch is DateTime f && s.LastMatch is DateTime l
            ? $"{f:dd/MM/yy} → {l:dd/MM/yy}" : "—");

        BrDiffChart.Bins = s.BrDiffHistogram;
        EnemyBrChart.Bins = s.EnemyBrHistogram;
        TeamImbalanceChart.Bins = s.TeamImbalanceHistogram;

        MapsList.Items.Clear();
        foreach (var m in s.Maps.Take(30))
        {
            var item = new ListViewItem
            {
                Content = $"{m.Map} — {m.Matches} {L.T("matches_short")}" +
                          (m.AvgBrDiff is double d ? $", {L.T("diff_short_fmt", FmtSigned(d))}" : "") +
                          (m.Kd is double kd ? $", K/D {kd:0.00} ({m.Kills}/{m.Deaths})" : "") +
                          (m.Matches > 0 && m.Matches > m.Wins || m.Wins > 0
                              ? $", {WrText(m.WinRate, m.Wins, m.Matches)}" : ""),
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
            ModesList.Items.Add($"{L.ModeLabel(m.Mode)} — {m.Matches} {L.T("matches_short")}, " +
                                L.T("wins_colon_fmt", m.Wins) +
                                (m.AvgBrDiff is double d ? $", {L.T("diff_short_fmt", FmtSigned(d))}" : ""));
        }

        WinRateByDiffList.ItemsSource = s.WinRateByDiff.Select((b, i) => new DiffBucketRow
        {
            Label = L.BucketLabel(i),
            LabelBrush = b.Matches == 0 ? MatchRow.DiffBrush(null) : MatchRow.DiffBrush(b.MidDiff),
            Matches = b.Matches,
            Wins = b.Wins,
            WinRateText = b.Matches > 0 ? $"{b.WinRate * 100:0}% ({b.Wins}/{b.Matches})" : "—",
            KdText = b.Kd is double kd ? kd.ToString("0.00")
                : (b.Kills > 0 ? "∞" : "—"),
        }).ToList();

        KillDeathChart.Series = s.KillDeathSeries.Select(t => new Controls.TimeSeries
        {
            Label = t.Label == "Kills cumulés" ? L.T("series_kills")
                : t.Label == "Morts cumulées" ? L.T("series_deaths") : t.Label,
            Color = t.Color,
            Values = t.Values,
        }).ToList();
        KillDeathChart.LeftLabel = s.TimelineFirst is DateTime tf ? tf.ToString("dd/MM/yy") : "";
        KillDeathChart.RightLabel = s.TimelineLast is DateTime tl ? tl.ToString("dd/MM/yy") : "";

        TopPlayersList.Items.Clear();
        foreach (var p in s.TopPlayers.Take(15))
        {
            TopPlayersList.Items.Add(
                $"{(string.IsNullOrEmpty(p.ClanTag) ? "" : "[" + p.ClanTag + "] ")}{p.Name} — " +
                L.T("kills_fmt", p.Kills, p.Deaths) +
                (p.Kd is double kd ? $", K/D {kd:0.00}" : "") +
                $", {p.Matches} {L.T("matches_short")}");
        }

        VehiclesList.Items.Clear();
        foreach (var v in s.Vehicles.Take(15))
        {
            VehiclesList.Items.Add($"{v.Vehicle} — {L.T("lines_fmt", v.Matches)}" +
                                   (v.Kd is double kd ? $", K/D {kd:0.00} ({v.Kills}/{v.Deaths})" : "") +
                                   $", {L.T("score_avg_fmt", v.AvgScore.ToString("0"))}");
        }

        ByHourList.Items.Clear();
        foreach (var h in s.ByHour.Where(h => h.Matches > 0))
        {
            ByHourList.Items.Add(
                $"{h.Hour:00}h — {h.Matches} {L.T("matches_short")}, {WrText(h.WinRate, h.Wins, h.Matches)}");
        }

        ByDayList.Items.Clear();
        string[] dayNames = { L.T("day_1"), L.T("day_2"), L.T("day_3"), L.T("day_4"), L.T("day_5"), L.T("day_6"), L.T("day_7") };
        foreach (var d in s.ByDay)
        {
            ByDayList.Items.Add(
                $"{dayNames[((int)d.Day + 6) % 7]} — {d.Matches} {L.T("matches_short")}, {WrText(d.WinRate, d.Wins, d.Matches)}");
        }

        ByNationsList.Items.Clear();
        foreach (var g in s.MyNations.Take(12))
        {
            ByNationsList.Items.Add($"{L.Country(g.Name)} — {L.T("lines_fmt", g.Matches)}" +
                                    (g.Kd is double kd ? $", K/D {kd:0.00} ({g.Kills}/{g.Deaths})" : ""));
        }

        ByClassesList.Items.Clear();
        foreach (var g in s.MyClasses.Take(12))
        {
            ByClassesList.Items.Add($"{L.CraftType(g.Name)} — {L.T("lines_fmt", g.Matches)}" +
                                    (g.Kd is double kd ? $", K/D {kd:0.00} ({g.Kills}/{g.Deaths})" : ""));
        }
    }

    private void RefreshMapFilter()
    {
        _updatingFilters = true;
        var selected = MapBox.SelectedItem is ComboBoxItem mi ? mi.Content?.ToString() : null;
        var allLabel = L.T("filter_all_maps");
        var allSelected = selected is null || selected == "Toutes" || selected == allLabel;
        MapBox.Items.Clear();
        MapBox.Items.Add(new ComboBoxItem { Content = allLabel, IsSelected = allSelected });
        var maps = (SourceBox?.SelectedIndex == 1
                ? _history.Select(en => en.MapName)
                : _matches.Select(m => m.MapName))
            .Where(str => !string.IsNullOrEmpty(str) && str != "?")
            .Distinct()
            .OrderBy(str => str, StringComparer.OrdinalIgnoreCase);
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
            L.T("msg_clear_text"),
            L.T("msg_clear_title"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes)
            return;
        try
        {
            HistoryStore.Clear();
            _history = new List<HistoryEntry>();
            RefreshMapFilter();
            RefreshView();
            StatusText.Text = L.T("status_cleared");
        }
        catch (Exception ex)
        {
            StatusText.Text = L.T("status_delete_fail") + ex.Message;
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
            c != L.T("filter_all_maps") && !string.Equals(map, c, StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    private List<ReplayMatch> ApplyMatchFilters(IEnumerable<ReplayMatch> matches) =>
        matches.Where(m => PassFilters(m.StartTimeUtc, m.Mode, m.MapName)).ToList();

    private List<HistoryEntry> ApplyEntryFilters(IEnumerable<HistoryEntry> entries) =>
        entries.Where(en => PassFilters(en.StartTimeUtc, en.Mode, en.MapName)).ToList();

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
            TeamSummary.Text = L.T("history_view_info_fmt", entries.Count, _history.Count);
            return;
        }

        var filteredMatches = ApplyMatchFilters(_matches);
        ShowMatches(filteredMatches);
        ShowSummary(StatsEngine.Compute(filteredMatches));
        RollingPanel.Visibility = Visibility.Collapsed;
        ActivityPanel.Visibility = Visibility.Collapsed;
        if (filteredMatches.Count < _matches.Count)
            TeamSummary.Text = "";
    }

    private static void ShowRolling(Controls.TimeSeriesChart chart, string label, List<double> values, Color color)
    {
        chart.Series = new List<Controls.TimeSeries>
        {
            new() { Label = label, Color = color, Values = values },
        };
        chart.LeftLabel = "";
        chart.RightLabel = values.Count > 0 ? values[^1].ToString(chart.ValueFormat) : "";
    }

    private void ShowHistorySummary(HistoryAggregate s, int shownCount)
    {
        CardsPanel.Children.Clear();
        AddCard(L.T("card_history"), s.Total.ToString());
        AddCard(L.T("card_winrate"), s.WithResult > 0
            ? $"{s.WinRate * 100:0}% ({s.Wins}{L.T("letter_win")}/{s.Losses}{L.T("letter_loss")})" : "—");
        AddCard(L.T("card_noresult"), (s.Total - s.WithResult).ToString());
        AddCard(L.T("card_streak_cur"), s.CurrentStreak > 0 ? $"{s.CurrentStreak}{L.T("letter_win")}"
            : s.CurrentStreak < 0 ? $"{-s.CurrentStreak}{L.T("letter_loss")}" : "—",
            valueBrush: s.CurrentStreak > 0 ? MatchRow.WinBrush
                : s.CurrentStreak < 0 ? MatchRow.UpTierBrush : null);
        AddCard(L.T("card_streak_w"), s.LongestWinStreak.ToString(), valueBrush: MatchRow.WinBrush);
        AddCard(L.T("card_streak_l"), s.LongestLossStreak.ToString(), valueBrush: MatchRow.UpTierBrush);
        AddCard(L.T("card_diff_avg"), FmtSigned(s.AvgBrDiff), MatchRow.DiffBrush(s.AvgBrDiff));
        AddCard(L.T("card_diff_maxavg"), FmtSigned(s.AvgBrDiffMax), MatchRow.DiffBrush(s.AvgBrDiffMax));
        AddCard(L.T("card_diff_maxseen"), FmtSigned(s.MaxBrDiffSeen), MatchRow.DiffBrush(s.MaxBrDiffSeen));
        AddCard(L.T("card_enemy_br"), Fmt(s.AvgEnemyBr));
        AddCard(L.T("card_my_br"), Fmt(s.AvgMyBr));
        AddCard(L.T("card_kd"), FmtKd(new PlayerMatchInfo { Name = "me", Kills = s.Kills, Deaths = s.Deaths }),
            tooltip: L.T("tooltip_kd_fmt", s.Kills, s.Deaths, s.Total));
        AddCard(L.T("card_kills"), s.Kills.ToString());
        AddCard(L.T("card_deaths"), s.Deaths.ToString());
        AddCard(L.T("card_assists"), s.Assists.ToString());
        AddCard(L.T("card_score_avg"), s.AvgScore is double sc ? sc.ToString("0") : "—");
        AddCard(L.T("card_score_min"), s.AvgScorePerMin is double spm ? spm.ToString("0") : "—");
        AddCard(L.T("card_enemies_up"), s.AvgEnemiesAbove is double up && s.AvgKnownEnemies is double kn
            ? $"{up:0.0} / {kn:0.0}" : "—",
            tooltip: L.T("tooltip_enemies_up"));
        AddCard(L.T("card_rank_avg"), s.AvgRank is double ar
            ? $"{ar:0.0}{L.T("rank_suffix")} (top {s.AvgTopPercent * 100:0}%)"
            : "—",
            tooltip: L.T("tooltip_rank"));
        AddCard(L.T("card_squad_matches"), s.SquadMatches > 0
            ? $"{s.SquadMatches} (WR {s.SquadWinRate * 100:0}%)" : "0");
        AddCard(L.T("card_wr_squad"), s.SquadMatches > 0
            ? WrText(s.SquadWinRate, s.SquadWins, s.SquadMatches) : "—");
        AddCard(L.T("card_wr_solo"), s.SoloMatches > 0
            ? WrText(s.SoloWinRate, s.SoloWins, s.SoloMatches) : "—");
        AddCard(L.T("card_wait"), s.AvgWaitTimeSec is double w ? $"{w:0}s" : "—");
        AddCard(L.T("card_period"), s.FirstMatch is DateTime f && s.LastMatch is DateTime l
            ? $"{f:dd/MM/yy} → {l:dd/MM/yy}" : "—");

        BrDiffChart.Bins = s.BrDiffHistogram;
        EnemyBrChart.Bins = s.EnemyBrHistogram;
        KillDeathChart.Series = s.KillDeathSeries.Select(t => new Controls.TimeSeries
        {
            Label = t.Label == "Kills cumulés" ? L.T("series_kills")
                : t.Label == "Morts cumulées" ? L.T("series_deaths") : t.Label,
            Color = t.Color,
            Values = t.Values,
        }).ToList();
        KillDeathChart.LeftLabel = s.FirstMatch is DateTime tf ? tf.ToString("dd/MM/yy") : "";
        KillDeathChart.RightLabel = s.LastMatch is DateTime tl ? tl.ToString("dd/MM/yy") : "";

        RollingPanel.Visibility = Visibility.Visible;
        ActivityPanel.Visibility = Visibility.Visible;
        BrOverTimeChart.Series = new List<Controls.TimeSeries>
        {
            new() { Label = L.T("series_my_br"), Color = Color.FromRgb(0x1A, 0x73, 0xE8), Values = s.MyBrSeries },
            new() { Label = L.T("series_enemy_br"), Color = Color.FromRgb(0xD9, 0x30, 0x25), Values = s.EnemyBrSeries },
        };
        BrOverTimeChart.LeftLabel = s.FirstMatch is DateTime bf ? bf.ToString("dd/MM/yy") : "";
        BrOverTimeChart.RightLabel = s.LastMatch is DateTime bl ? bl.ToString("dd/MM/yy") : "";
        DailyChart.Series = new List<Controls.TimeSeries>
        {
            new() { Label = L.T("series_daily"), Color = Color.FromRgb(0x7B, 0x3F, 0xB5), Values = s.DailyMatches },
        };
        DailyChart.LeftLabel = s.DailyFirstDay is DateTime df ? df.ToString("dd/MM/yy") : "";
        DailyChart.RightLabel = s.DailyFirstDay is DateTime df2
            ? df2.AddDays(s.DailyMatches.Count - 1).ToString("dd/MM/yy") : "";
        ShowRolling(RollingWrChart, L.T("series_roll_wr"), s.RollingWinRate, Color.FromRgb(0x1E, 0x8E, 0x3E));
        ShowRolling(RollingKdChart, L.T("series_roll_kd"), s.RollingKd, Color.FromRgb(0x1A, 0x73, 0xE8));
        ShowRolling(RollingBrDiffChart, L.T("series_roll_brdiff"), s.RollingBrDiff, Color.FromRgb(0xE3, 0x74, 0x00));

        MapsList.Items.Clear();
        foreach (var m in s.Maps.Take(30))
        {
            var item = new ListViewItem
            {
                Content = $"{m.Map} — {m.Matches} {L.T("matches_short")}" +
                          (m.AvgBrDiff is double d ? $", {L.T("diff_short_fmt", FmtSigned(d))}" : "") +
                          (m.Kd is double kd ? $", K/D {kd:0.00} ({m.Kills}/{m.Deaths})" : "") +
                          (m.Matches > 0 && (m.Matches > m.Wins || m.Wins > 0)
                              ? $", {WrText(m.WinRate, m.Wins, m.Matches)}" : ""),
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
            ModesList.Items.Add($"{L.ModeLabel(m.Mode)} — {m.Matches} {L.T("matches_short")}, " +
                                L.T("wins_colon_fmt", m.Wins) +
                                (m.AvgBrDiff is double d ? $", {L.T("diff_short_fmt", FmtSigned(d))}" : ""));
        }

        WinRateByDiffList.ItemsSource = s.WinRateByDiff.Select((b, i) => new DiffBucketRow
        {
            Label = L.BucketLabel(i),
            LabelBrush = b.Matches == 0 ? MatchRow.DiffBrush(null) : MatchRow.DiffBrush(b.MidDiff),
            Matches = b.Matches,
            Wins = b.Wins,
            WinRateText = b.Matches > 0 ? $"{b.WinRate * 100:0}% ({b.Wins}/{b.Matches})" : "—",
            KdText = b.Kd is double kd ? kd.ToString("0.00")
                : (b.Kills > 0 ? "∞" : "—"),
        }).ToList();

        TopPlayersList.Items.Clear();
        TopPlayersList.Items.Add(L.T("history_unavailable"));
        VehiclesList.Items.Clear();
        VehiclesList.Items.Add(L.T("history_unavailable"));

        ByHourList.Items.Clear();
        foreach (var h in s.ByHour.Where(h => h.Matches > 0))
        {
            ByHourList.Items.Add(
                $"{h.Hour:00}h — {h.Matches} {L.T("matches_short")}, {WrText(h.WinRate, h.Wins, h.Matches)}");
        }

        ByDayList.Items.Clear();
        string[] dayNames = { L.T("day_1"), L.T("day_2"), L.T("day_3"), L.T("day_4"), L.T("day_5"), L.T("day_6"), L.T("day_7") };
        foreach (var d in s.ByDay)
        {
            ByDayList.Items.Add(
                $"{dayNames[((int)d.Day + 6) % 7]} — {d.Matches} {L.T("matches_short")}, {WrText(d.WinRate, d.Wins, d.Matches)}");
        }

        ByNationsList.Items.Clear();
        foreach (var g in s.Nations.Take(12))
        {
            ByNationsList.Items.Add($"{L.Country(g.Name)} — {L.T("lines_fmt", g.Matches)}" +
                                    (g.Kd is double kd ? $", K/D {kd:0.00} ({g.Kills}/{g.Deaths})" : ""));
        }

        ByClassesList.Items.Clear();
        foreach (var g in s.Classes.Take(12))
        {
            ByClassesList.Items.Add($"{L.CraftType(g.Name)} — {L.T("lines_fmt", g.Matches)}" +
                                    (g.Kd is double kd ? $", K/D {kd:0.00} ({g.Kills}/{g.Deaths})" : ""));
        }
    }

    private void AddCard(string title, string value, Brush? valueBrush = null, string? tooltip = null)
    {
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
            ? L.T("team_me_fmt", lt, Fmt(m.MyTeamBr?.MaxBr), Fmt(m.MyTeamBr?.AvgMaxBr)) +
              L.T("team_enemy_fmt", Fmt(m.EnemyTeamBr?.MaxBr), Fmt(m.EnemyTeamBr?.AvgMaxBr))
            : L.T("team_missing");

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
            return Line(L.T("detail_my_score"), L.T("detail_author_unknown"));
        var rank = AuthorRank(m) is { } r ? L.T("detail_rank_fmt", r.Rank, r.Size) : "";
        var spm = m.TimePlayedSec > 0
            ? $", {me.Score * 60.0 / m.TimePlayedSec:0} {L.T("detail_score_min")}" : "";
        return Line(L.T("detail_my_score"),
            $"{me.Kills} / {me.Deaths} / {me.Assists} — {me.Score}{spm} — K/D {FmtKd(me)}{rank}");
    }

    private static string Line(string label, string value) => label.PadRight(17) + ": " + value;

    private static string BuildDetails(ReplayMatch m)
    {
        var lines = new List<string>
        {
            Line(L.T("detail_file"), m.FileName),
            Line(L.T("detail_replay_version"), m.ReplayVersion.ToString(CultureInfo.InvariantCulture)),
            Line(L.T("detail_date"), m.StartTimeUtc == default ? "?" : m.StartTimeUtc.ToString("dd/MM/yyyy HH:mm:ss")),
            Line(L.T("detail_map"), $"{m.MapName} ({m.Level})"),
            Line(L.T("detail_mission"), m.MissionPath),
            Line(L.T("detail_battle_type"), $"{m.BattleType} / {m.BattleClass}"),
            Line(L.T("detail_mode"), $"{m.Mode} — {L.SessionName(m.SessionKind)}"),
            Line(L.T("detail_weather"), $"{m.Environment}, {m.Visibility}"),
            Line(L.T("detail_vehicles_allowed"),
                $"{L.T("craft_tank")}={m.TanksAllowed}, {L.T("craft_plane")}={m.PlanesAllowed}, " +
                $"{L.T("craft_helicopter")}={m.HelicoptersAllowed}, {L.T("craft_ship")}={m.ShipsAllowed}"),
            Line(L.T("detail_limit"), $"{m.TimeLimitMin} min, {m.ScoreLimit}"),
            Line(L.T("detail_time_played"), $"{m.TimePlayedSec:0}s"),
            Line(L.T("detail_author"), $"{m.AuthorName} ({m.AuthorUserId})"),
            Line(L.T("detail_result"), $"{L.Result(m.StatusRaw)} ({m.StatusRaw})"),
            Line(L.T("detail_players"),
                $"{m.Players.Count} ({L.T("detail_team_fmt", 1, m.Team1Count)}, {L.T("detail_team_fmt", 2, m.Team2Count)})"),
            AuthorLine(m),
            Line(L.T("detail_my_br"), Fmt(m.MyLineupBr)),
            Line(L.T("detail_enemy_br"),
                $"{Fmt(m.EnemyTeamBr?.AvgMaxBr)} — max {Fmt(m.EnemyTeamBr?.MaxBr)}, min {Fmt(m.EnemyTeamBr?.MinBr)}"),
            Line(L.T("detail_diff"), $"{FmtSigned(m.BrDiffAvg)} / {FmtSigned(m.BrDiffMax)}"),
            "",
            L.T("detail_players_list"),
        };
        var t1 = ReplayParser.ComputeTeamBr(m.Players, 1);
        var t2 = ReplayParser.ComputeTeamBr(m.Players, 2);
        if (t1.AvgMaxBr is double a1 && t2.AvgMaxBr is double a2)
            lines.Insert(lines.Count - 3,
                Line(L.T("detail_teams_diff"),
                    $"{(a1 - a2).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)} " +
                    L.T("detail_teams_detail", Fmt(a1), Fmt(a2))));
        var me = FindAuthor(m);
        if (me is { SquadId: var sq } && sq != 0)
            lines.Insert(lines.Count - 4,
                Line(L.T("detail_my_squad"),
                    L.T("detail_players_count_fmt", m.Players.Count(p => p.Team == me.Team && p.SquadId == sq), sq)));
        if (m.MyLineupBr is double myBr && m.LocalTeam is int lt)
        {
            int above = m.Players.Count(p => p.Team != lt && p.MaxBr is double b && b > myBr + 0.05);
            int known = m.Players.Count(p => p.Team != lt && p.MaxBr.HasValue);
            lines.Insert(lines.Count - 2,
                Line(L.T("detail_enemies_up"), $"{above} / {known} {L.T("detail_above_br")}"));
        }
        var unknown = m.Players.SelectMany(p => p.Crafts)
            .Where(c => !c.Br.HasValue)
            .Select(c => c.Name)
            .Distinct()
            .ToList();
        if (unknown.Count > 0)
            lines.Insert(lines.Count - 2,
                Line(L.T("detail_unknown_br"), $"{string.Join(", ", unknown)} {L.T("detail_missing_db")}"));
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
            StatusText.Text = L.T("status_nothing_to_export");
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = L.T("dialog_export_title"),
            Filter = "CSV (*.csv)|*.csv",
            FileName = "wt-replays-stats.csv",
        };
        if (dialog.ShowDialog(this) != true)
            return;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine(L.T("csv_header"));
        foreach (var m in _matches)
        {
            var me = FindAuthor(m);
            sb.Append(m.StartTimeUtc == default ? "" : m.StartTimeUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm")).Append(';');
            sb.Append(Escape(m.MapName)).Append(';');
            sb.Append(m.Mode).Append(';');
            sb.Append(Escape(m.IsServerReplay ? L.T("replay_server") : L.SessionName(m.SessionKind))).Append(';');
            sb.Append(m.Players.Count).Append(';');
            sb.Append(CsvNum(m.MyLineupBr)).Append(';');
            sb.Append(CsvNum(m.EnemyTeamBr?.AvgMaxBr)).Append(';');
            sb.Append(CsvNum(m.BrDiffAvg)).Append(';');
            sb.Append(CsvNum(m.BrDiffMax)).Append(';');
            sb.Append(me?.Kills.ToString() ?? "").Append(';');
            sb.Append(me?.Deaths.ToString() ?? "").Append(';');
            sb.Append(me is null ? "" : FmtKd(me).Replace("∞", "inf")).Append(';');
            sb.Append(Escape(L.Result(m.StatusRaw))).Append(';');
            sb.AppendLine(Escape(m.FileName));
        }
        File.WriteAllText(dialog.FileName, sb.ToString(), System.Text.Encoding.UTF8);
        StatusText.Text = L.T("status_exported") + dialog.FileName;

        static string Escape(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        static string CsvNum(double? v) =>
            v.HasValue ? v.Value.ToString("0.0") : "";
    }
}
