using TournamentManager.Data;
using TournamentManager.Models;

namespace TournamentManager.UI.Dialogs;

/// <summary>
/// Детальная карточка профиля игрока: индивидуальная статистика, история всех его матчей и список турниров.
/// </summary>
public class PlayerProfileDialog : Form
{
    private readonly int _playerId;
    private readonly PlayerRepository _playerRepo;
    private readonly StatisticsRepository _statsRepo;

    private readonly DataGridView _gridMatches = new();
    private readonly DataGridView _gridTournaments = new();

    private Label _lblRatingVal = null!;
    private Label _lblTitlesVal = null!;
    private Label _lblWinRateVal = null!;
    private Label _lblBalanceVal = null!;

    public PlayerProfileDialog(int playerId, PlayerRepository playerRepo, StatisticsRepository statsRepo)
    {
        _playerId = playerId;
        _playerRepo = playerRepo;
        _statsRepo = statsRepo;

        var player = _playerRepo.GetById(playerId)
            ?? throw new InvalidOperationException("Участник не найден.");

        Text = $"Профиль и статистика игрока — {player.DisplayName}";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(860, 560);
        Size = new Size(940, 620);
        BackColor = AppTheme.PageBg;
        Font = AppTheme.RegularFont;

        BuildLayout(player);
        LoadStatistics();
    }

    private void BuildLayout(Player player)
    {
        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 165,
            BackColor = Color.White,
            Padding = new Padding(20, 14, 20, 12)
        };
        topPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderColor);
            e.Graphics.DrawLine(pen, 0, topPanel.Height - 1, topPanel.Width, topPanel.Height - 1);
        };

        var lblName = new Label
        {
            Text = player.DisplayName,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(20, 14),
            AutoSize = true
        };

        string statusText = player.IsActive ? "Активный игрок" : "В архиве";
        string notesInfo = string.IsNullOrWhiteSpace(player.Notes) ? "" : $"  •  {player.Notes}";
        var lblMeta = new Label
        {
            Text = $"{statusText}  •  В базе с {player.CreatedAt:dd.MM.yyyy}{notesInfo}",
            Font = AppTheme.RegularFont,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(22, 46),
            AutoSize = true
        };

        var kpiFlow = new FlowLayoutPanel
        {
            Location = new Point(20, 76),
            Size = new Size(880, 82),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        kpiFlow.Controls.Add(AppTheme.CreateKpiCard("ТЕКУЩИЙ РЕЙТИНГ", out _lblRatingVal, AppTheme.Primary));
        kpiFlow.Controls.Add(AppTheme.CreateKpiCard("ТУРНИРЫ / ТИТУЛЫ", out _lblTitlesVal, AppTheme.Warning));
        kpiFlow.Controls.Add(AppTheme.CreateKpiCard("ПОБЕДЫ / ВИНРЕЙТ", out _lblWinRateVal, AppTheme.Success));
        kpiFlow.Controls.Add(AppTheme.CreateKpiCard("БАЛАНС ОЧКОВ", out _lblBalanceVal, AppTheme.TextSecondary));

        topPanel.Controls.Add(lblName);
        topPanel.Controls.Add(lblMeta);
        topPanel.Controls.Add(kpiFlow);

        var bottomBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            BackColor = Color.White,
            Padding = new Padding(20, 9, 20, 9)
        };
        var btnClose = AppTheme.CreateSecondaryButton("Закрыть", 120, 34);
        btnClose.Dock = DockStyle.Right;
        btnClose.Click += (_, _) => Close();
        bottomBar.Controls.Add(btnClose);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.BoldFont,
            Padding = new Point(14, 6)
        };

        var tabMatches = new TabPage("История матчей игрока") { BackColor = Color.White, Padding = new Padding(10) };
        ConfigureMatchesGrid();
        tabMatches.Controls.Add(_gridMatches);

        var tabTournaments = new TabPage("Участие в турнирах") { BackColor = Color.White, Padding = new Padding(10) };
        ConfigureTournamentsGrid();
        tabTournaments.Controls.Add(_gridTournaments);

        tabs.TabPages.Add(tabMatches);
        tabs.TabPages.Add(tabTournaments);

        var contentWrapper = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 12, 16, 12),
            BackColor = AppTheme.PageBg
        };
        contentWrapper.Controls.Add(tabs);

        Controls.Add(contentWrapper);
        Controls.Add(bottomBar);
        Controls.Add(topPanel);
    }

    private void ConfigureMatchesGrid()
    {
        AppTheme.StyleDataGridView(_gridMatches);
        _gridMatches.Dock = DockStyle.Fill;

        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Дата", DataPropertyName = "DateText", Width = 120 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Турнир", DataPropertyName = "TournamentName", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 170 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Стадия", DataPropertyName = "StageName", Width = 125 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Соперник", DataPropertyName = "OpponentName", Width = 200 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Счёт", DataPropertyName = "ScoreForPlayer", Width = 80 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Исход", DataPropertyName = "OutcomeText", Width = 105 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Рейтинг", DataPropertyName = "RatingDeltaText", Width = 85 });

        _gridMatches.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || _gridMatches.Columns[e.ColumnIndex].DataPropertyName != "OutcomeText")
                return;

            string? val = e.Value?.ToString();
            if (val == "Победа")
            {
                e.CellStyle!.ForeColor = Color.FromArgb(22, 101, 52);
                e.CellStyle.Font = AppTheme.BoldFont;
            }
            else if (val == "Поражение")
            {
                e.CellStyle!.ForeColor = AppTheme.Danger;
            }
        };
    }

    private void ConfigureTournamentsGrid()
    {
        AppTheme.StyleDataGridView(_gridTournaments);
        _gridTournaments.Dock = DockStyle.Fill;

        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Дата", DataPropertyName = "DateText", Width = 105 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Турнир", DataPropertyName = "TournamentName", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 200 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Дисциплина", DataPropertyName = "Discipline", Width = 160 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Посев", DataPropertyName = "SeedText", Width = 75 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Старт. рейтинг", DataPropertyName = "RatingAtStart", Width = 115 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Матчи (В-П)", DataPropertyName = "RecordText", Width = 105 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Итоговый результат", DataPropertyName = "FinalPlaceText", Width = 165 });
    }

    private void LoadStatistics()
    {
        var summary = _statsRepo.GetPlayerLeaderboard()
            .FirstOrDefault(s => s.PlayerId == _playerId);

        if (summary != null)
        {
            _lblRatingVal.Text = summary.CurrentRating.ToString();
            _lblTitlesVal.Text = $"{summary.TournamentsPlayed} / {summary.TournamentsWon}";
            _lblWinRateVal.Text = $"{summary.Wins}-{summary.Losses} ({summary.WinRatePercent:0.#}%)";
            string sign = summary.PointsDiff > 0 ? "+" : "";
            _lblBalanceVal.Text = $"{summary.PointsScored}:{summary.PointsConceded} ({sign}{summary.PointsDiff})";
        }

        var matchRows = _statsRepo.GetMatchHistory(playerId: _playerId)
            .Select(m =>
            {
                bool isP1 = m.Player1Id == _playerId;
                string opponent = isP1 ? m.Player2Name : m.Player1Name;
                int myScore = isP1 ? m.Score1 : m.Score2;
                int oppScore = isP1 ? m.Score2 : m.Score1;
                bool won = m.WinnerId == _playerId;
                int delta = isP1 ? m.RatingDelta1 : m.RatingDelta2;

                return new
                {
                    DateText = m.PlayedAt?.ToString("dd.MM.yyyy HH:mm") ?? "—",
                    m.TournamentName,
                    m.StageName,
                    OpponentName = opponent,
                    ScoreForPlayer = $"{myScore} : {oppScore}",
                    OutcomeText = won ? "Победа" : "Поражение",
                    RatingDeltaText = delta > 0 ? $"+{delta}" : delta.ToString()
                };
            })
            .ToList();

        _gridMatches.DataSource = matchRows;

        var tournamentRows = _statsRepo.GetPlayerTournaments(_playerId)
            .Select(t => new
            {
                DateText = t.StartDate.ToString("dd.MM.yyyy"),
                t.TournamentName,
                Discipline = string.IsNullOrWhiteSpace(t.Discipline) ? "—" : t.Discipline,
                SeedText = t.SeedNumber > 0 ? $"#{t.SeedNumber}" : "—",
                t.RatingAtStart,
                RecordText = $"{t.MatchesWon} - {t.MatchesLost}",
                t.FinalPlaceText
            })
            .ToList();

        _gridTournaments.DataSource = tournamentRows;
    }
}
