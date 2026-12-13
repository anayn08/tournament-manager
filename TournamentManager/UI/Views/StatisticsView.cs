using TournamentManager.Data;
using TournamentManager.UI.Dialogs;

namespace TournamentManager.UI.Views;

/// <summary>
/// Экран сводной статистики участников (таблица лидеров) и общего журнала истории матчей.
/// </summary>
public class StatisticsView : UserControl
{
    private readonly PlayerRepository _playerRepo;
    private readonly TournamentRepository _tournamentRepo;
    private readonly StatisticsRepository _statsRepo;

    private Label _lblKpiPlayers = null!;
    private Label _lblKpiTournaments = null!;
    private Label _lblKpiCompletedTournaments = null!;
    private Label _lblKpiMatches = null!;

    // Фильтры вкладки рейтинга
    private readonly TextBox _txtLeaderSearch = new();
    private readonly CheckBox _chkLeaderActiveOnly = new();
    private readonly DataGridView _gridLeaderboard = new();

    // Фильтры вкладки истории матчей
    private readonly ComboBox _cmbTournamentFilter = new();
    private readonly ComboBox _cmbPlayerFilter = new();
    private readonly TextBox _txtMatchSearch = new();
    private readonly DataGridView _gridMatchHistory = new();
    private bool _suppressHistoryFilterEvents;

    public StatisticsView(
        PlayerRepository playerRepo,
        TournamentRepository tournamentRepo,
        StatisticsRepository statsRepo)
    {
        _playerRepo = playerRepo;
        _tournamentRepo = tournamentRepo;
        _statsRepo = statsRepo;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBg;
        Font = AppTheme.RegularFont;

        BuildLayout();
    }

    private void BuildLayout()
    {
        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 148,
            BackColor = Color.White,
            Padding = new Padding(24, 14, 24, 12)
        };
        topPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderColor);
            e.Graphics.DrawLine(pen, 0, topPanel.Height - 1, topPanel.Width, topPanel.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = "Статистика участников и история матчей",
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(24, 12),
            AutoSize = true
        };

        var kpiFlow = new FlowLayoutPanel
        {
            Location = new Point(24, 54),
            Size = new Size(920, 84),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        kpiFlow.Controls.Add(AppTheme.CreateKpiCard("УЧАСТНИКОВ В БАЗЕ", out _lblKpiPlayers, AppTheme.Primary));
        kpiFlow.Controls.Add(AppTheme.CreateKpiCard("ВСЕГО ТУРНИРОВ", out _lblKpiTournaments, AppTheme.Warning));
        kpiFlow.Controls.Add(AppTheme.CreateKpiCard("ЗАВЕРШЕНО ТУРНИРОВ", out _lblKpiCompletedTournaments, AppTheme.Success));
        kpiFlow.Controls.Add(AppTheme.CreateKpiCard("СЫГРАНО МАТЧЕЙ", out _lblKpiMatches, AppTheme.TextSecondary));

        topPanel.Controls.Add(lblTitle);
        topPanel.Controls.Add(kpiFlow);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.BoldFont,
            Padding = new Point(14, 6)
        };

        var tabLeaderboard = new TabPage("Рейтинг и статистика игроков")
        {
            BackColor = Color.White,
            Padding = new Padding(12)
        };
        BuildLeaderboardTab(tabLeaderboard);

        var tabHistory = new TabPage("Общая история матчей")
        {
            BackColor = Color.White,
            Padding = new Padding(12)
        };
        BuildHistoryTab(tabHistory);

        tabs.TabPages.Add(tabLeaderboard);
        tabs.TabPages.Add(tabHistory);

        var wrapper = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 14, 20, 20),
            BackColor = AppTheme.PageBg
        };
        wrapper.Controls.Add(tabs);

        Controls.Add(wrapper);
        Controls.Add(topPanel);
    }

    private void BuildLeaderboardTab(TabPage tab)
    {
        var filterBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = Color.White
        };

        _txtLeaderSearch.PlaceholderText = "Поиск игрока по ФИО или никнейму...";
        _txtLeaderSearch.Font = AppTheme.RegularFont;
        _txtLeaderSearch.SetBounds(2, 8, 280, 30);
        _txtLeaderSearch.TextChanged += (_, _) => LoadLeaderboard();

        _chkLeaderActiveOnly.Text = "Только активные игроки";
        _chkLeaderActiveOnly.Font = AppTheme.RegularFont;
        _chkLeaderActiveOnly.Location = new Point(296, 11);
        _chkLeaderActiveOnly.AutoSize = true;
        _chkLeaderActiveOnly.CheckedChanged += (_, _) => LoadLeaderboard();

        var btnOpenProfile = AppTheme.CreatePrimaryButton("Открыть карточку игрока", 210, 32);
        btnOpenProfile.Dock = DockStyle.Right;
        btnOpenProfile.Click += (_, _) => OpenSelectedPlayerCard();

        filterBar.Controls.Add(btnOpenProfile);
        filterBar.Controls.Add(_txtLeaderSearch);
        filterBar.Controls.Add(_chkLeaderActiveOnly);

        AppTheme.StyleDataGridView(_gridLeaderboard);
        _gridLeaderboard.Dock = DockStyle.Fill;

        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Место", DataPropertyName = "Rank", Width = 65 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Участник",
            DataPropertyName = "DisplayName",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = 210
        });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Рейтинг", DataPropertyName = "CurrentRating", Width = 95 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Титулов (1 м.)", DataPropertyName = "TournamentsWon", Width = 115 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Топ-3", DataPropertyName = "PodiumCount", Width = 75 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Турниров", DataPropertyName = "TournamentsPlayed", Width = 95 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Матчей", DataPropertyName = "MatchesPlayed", Width = 85 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Побед", DataPropertyName = "Wins", Width = 80 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Пораж.", DataPropertyName = "Losses", Width = 80 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Винрейт", DataPropertyName = "WinRateText", Width = 95 });
        _gridLeaderboard.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Очки (+/-)", DataPropertyName = "PointsText", Width = 120 });

        _gridLeaderboard.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                OpenSelectedPlayerCard();
        };

        _gridLeaderboard.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0)
                return;
            string prop = _gridLeaderboard.Columns[e.ColumnIndex].DataPropertyName;
            if (prop == "CurrentRating")
            {
                e.CellStyle!.Font = AppTheme.BoldFont;
                e.CellStyle.ForeColor = AppTheme.Primary;
            }
            else if (prop == "TournamentsWon" && e.Value is int won && won > 0)
            {
                e.CellStyle!.Font = AppTheme.BoldFont;
                e.CellStyle.ForeColor = Color.FromArgb(180, 83, 9);
            }
        };

        tab.Controls.Add(_gridLeaderboard);
        tab.Controls.Add(filterBar);
    }

    private void BuildHistoryTab(TabPage tab)
    {
        var filterBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = Color.White
        };

        var lblT = new Label
        {
            Text = "Турнир:",
            Font = AppTheme.SmallBoldFont,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(2, 14),
            AutoSize = true
        };

        _cmbTournamentFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbTournamentFilter.Font = AppTheme.RegularFont;
        _cmbTournamentFilter.SetBounds(62, 9, 230, 28);
        _cmbTournamentFilter.SelectedIndexChanged += (_, _) =>
        {
            if (!_suppressHistoryFilterEvents)
                LoadMatchHistory();
        };

        var lblP = new Label
        {
            Text = "Игрок:",
            Font = AppTheme.SmallBoldFont,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(304, 14),
            AutoSize = true
        };

        _cmbPlayerFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbPlayerFilter.Font = AppTheme.RegularFont;
        _cmbPlayerFilter.SetBounds(354, 9, 220, 28);
        _cmbPlayerFilter.SelectedIndexChanged += (_, _) =>
        {
            if (!_suppressHistoryFilterEvents)
                LoadMatchHistory();
        };

        _txtMatchSearch.PlaceholderText = "Быстрый поиск по матчу...";
        _txtMatchSearch.Font = AppTheme.RegularFont;
        _txtMatchSearch.SetBounds(588, 9, 210, 28);
        _txtMatchSearch.TextChanged += (_, _) =>
        {
            if (!_suppressHistoryFilterEvents)
                LoadMatchHistory();
        };

        var btnResetFilters = AppTheme.CreateSecondaryButton("Сбросить", 96, 28);
        btnResetFilters.Location = new Point(808, 9);
        btnResetFilters.Click += (_, _) =>
        {
            _suppressHistoryFilterEvents = true;
            if (_cmbTournamentFilter.Items.Count > 0) _cmbTournamentFilter.SelectedIndex = 0;
            if (_cmbPlayerFilter.Items.Count > 0) _cmbPlayerFilter.SelectedIndex = 0;
            _txtMatchSearch.Clear();
            _suppressHistoryFilterEvents = false;
            LoadMatchHistory();
        };

        filterBar.Controls.AddRange(new Control[]
        {
            lblT, _cmbTournamentFilter, lblP, _cmbPlayerFilter, _txtMatchSearch, btnResetFilters
        });

        AppTheme.StyleDataGridView(_gridMatchHistory);
        _gridMatchHistory.Dock = DockStyle.Fill;

        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Дата и время", DataPropertyName = "DateText", Width = 125 });
        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Турнир", DataPropertyName = "TournamentName", Width = 200 });
        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Стадия", DataPropertyName = "StageName", Width = 125 });
        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Игрок 1", DataPropertyName = "Player1Name", Width = 185 });
        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Счёт", DataPropertyName = "ScoreText", Width = 75 });
        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Игрок 2", DataPropertyName = "Player2Name", Width = 185 });
        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Победитель", DataPropertyName = "WinnerName", Width = 180 });
        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Эло (И1 / И2)", DataPropertyName = "DeltaText", Width = 105 });
        _gridMatchHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Примечание",
            DataPropertyName = "Notes",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = 140
        });

        _gridMatchHistory.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0)
                return;
            string prop = _gridMatchHistory.Columns[e.ColumnIndex].DataPropertyName;
            if (prop == "ScoreText")
            {
                e.CellStyle!.Font = AppTheme.BoldFont;
            }
            else if (prop == "WinnerName")
            {
                e.CellStyle!.ForeColor = Color.FromArgb(22, 101, 52);
                e.CellStyle.Font = AppTheme.BoldFont;
            }
        };

        tab.Controls.Add(_gridMatchHistory);
        tab.Controls.Add(filterBar);
    }

    public void RefreshData()
    {
        var dash = _statsRepo.GetDashboardSummary();
        _lblKpiPlayers.Text = $"{dash.TotalPlayers} (акт. {dash.ActivePlayers})";
        _lblKpiTournaments.Text = dash.TotalTournaments.ToString();
        _lblKpiCompletedTournaments.Text = dash.CompletedTournaments.ToString();
        _lblKpiMatches.Text = dash.TotalCompletedMatches.ToString();

        ReloadFilterCombos();
        LoadLeaderboard();
        LoadMatchHistory();
    }

    private void ReloadFilterCombos()
    {
        _suppressHistoryFilterEvents = true;

        int? prevTid = (_cmbTournamentFilter.SelectedItem as FilterComboItem)?.Id;
        int? prevPid = (_cmbPlayerFilter.SelectedItem as FilterComboItem)?.Id;

        _cmbTournamentFilter.Items.Clear();
        _cmbTournamentFilter.Items.Add(new FilterComboItem(null, "Все турниры"));
        foreach (var t in _tournamentRepo.GetAll())
            _cmbTournamentFilter.Items.Add(new FilterComboItem(t.Id, t.Name));
        SelectFilterItem(_cmbTournamentFilter, prevTid);

        _cmbPlayerFilter.Items.Clear();
        _cmbPlayerFilter.Items.Add(new FilterComboItem(null, "Все игроки"));
        foreach (var p in _playerRepo.GetAll())
            _cmbPlayerFilter.Items.Add(new FilterComboItem(p.Id, p.DisplayName));
        SelectFilterItem(_cmbPlayerFilter, prevPid);

        _suppressHistoryFilterEvents = false;
    }

    private static void SelectFilterItem(ComboBox combo, int? id)
    {
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is FilterComboItem item && item.Id == id)
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        if (combo.Items.Count > 0)
            combo.SelectedIndex = 0;
    }

    private void LoadLeaderboard()
    {
        var list = _statsRepo.GetPlayerLeaderboard(_txtLeaderSearch.Text, _chkLeaderActiveOnly.Checked);
        var rows = list.Select((s, i) =>
        {
            string diffSign = s.PointsDiff > 0 ? "+" : "";
            return new LeaderboardRow
            {
                PlayerId = s.PlayerId,
                Rank = i + 1,
                DisplayName = s.DisplayName,
                CurrentRating = s.CurrentRating,
                TournamentsWon = s.TournamentsWon,
                PodiumCount = s.PodiumCount,
                TournamentsPlayed = s.TournamentsPlayed,
                MatchesPlayed = s.MatchesPlayed,
                Wins = s.Wins,
                Losses = s.Losses,
                WinRateText = $"{s.WinRatePercent:0.#}%",
                PointsText = $"{s.PointsScored}:{s.PointsConceded} ({diffSign}{s.PointsDiff})"
            };
        }).ToList();

        _gridLeaderboard.DataSource = rows;
    }

    private void LoadMatchHistory()
    {
        int? tid = (_cmbTournamentFilter.SelectedItem as FilterComboItem)?.Id;
        int? pid = (_cmbPlayerFilter.SelectedItem as FilterComboItem)?.Id;

        var history = _statsRepo.GetMatchHistory(pid, tid, _txtMatchSearch.Text);
        var rows = history.Select(h =>
        {
            string d1 = h.RatingDelta1 > 0 ? $"+{h.RatingDelta1}" : h.RatingDelta1.ToString();
            string d2 = h.RatingDelta2 > 0 ? $"+{h.RatingDelta2}" : h.RatingDelta2.ToString();

            return new
            {
                DateText = h.PlayedAt?.ToString("dd.MM.yyyy HH:mm") ?? "—",
                h.TournamentName,
                h.StageName,
                h.Player1Name,
                h.ScoreText,
                h.Player2Name,
                h.WinnerName,
                DeltaText = $"{d1} / {d2}",
                h.Notes
            };
        }).ToList();

        _gridMatchHistory.DataSource = rows;
    }

    private void OpenSelectedPlayerCard()
    {
        if (_gridLeaderboard.SelectedRows.Count == 0 ||
            _gridLeaderboard.SelectedRows[0].DataBoundItem is not LeaderboardRow row)
        {
            MessageBox.Show("Выберите игрока в таблице рейтинга.", "Внимание",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new PlayerProfileDialog(row.PlayerId, _playerRepo, _statsRepo);
        dlg.ShowDialog(this);
    }

    private sealed record FilterComboItem(int? Id, string Title)
    {
        public override string ToString() => Title;
    }

    private sealed class LeaderboardRow
    {
        public int PlayerId { get; init; }
        public int Rank { get; init; }
        public string DisplayName { get; init; } = string.Empty;
        public int CurrentRating { get; init; }
        public int TournamentsWon { get; init; }
        public int PodiumCount { get; init; }
        public int TournamentsPlayed { get; init; }
        public int MatchesPlayed { get; init; }
        public int Wins { get; init; }
        public int Losses { get; init; }
        public string WinRateText { get; init; } = string.Empty;
        public string PointsText { get; init; } = string.Empty;
    }
}
