using TournamentManager.Data;
using TournamentManager.Models;
using TournamentManager.Services;
using TournamentManager.UI.Controls;
using TournamentManager.UI.Dialogs;

namespace TournamentManager.UI.Views;

/// <summary>
/// Рабочее пространство управления конкретным турниром:
/// заявка и посев участников, интерактивная визуальная сетка, таблица матчей и пьедестал призёров.
/// </summary>
public class TournamentWorkspaceControl : UserControl
{
    private readonly PlayerRepository _playerRepo;
    private readonly TournamentRepository _tournamentRepo;
    private readonly MatchRepository _matchRepo;
    private readonly StatisticsRepository _statsRepo;
    private readonly SingleEliminationService _bracketService;

    private int _tournamentId;
    private Tournament? _tournament;
    private List<Match> _currentMatches = new();

    // Шапка
    private readonly Label _lblTitle = new();
    private readonly Label _lblStatusBadge = new();
    private readonly Label _lblMeta = new();
    private readonly Panel _podiumBanner = new();
    private readonly Label _lblPodiumText = new();

    // Кнопки управления турниром
    private Button _btnStartBracket = null!;
    private Button _btnExportPng = null!;
    private Button _btnResetBracket = null!;
    private Button _btnSettings = null!;

    // Вкладки
    private readonly TabControl _tabs = new();
    private readonly TabPage _tabBracket = new("Визуальная турнирная сетка");
    private readonly TabPage _tabMatches = new("Матчи по раундам (таблица)");
    private readonly TabPage _tabParticipants = new("Участники и посев");

    // Компоненты вкладки сетки
    private readonly BracketCanvasControl _bracketCanvas = new();

    // Компоненты вкладки матчей
    private readonly ComboBox _cmbStageFilter = new();
    private readonly DataGridView _gridMatches = new();
    private bool _suppressStageFilterEvent;

    // Компоненты вкладки участников
    private readonly SplitContainer _splitParticipants = new();
    private readonly DataGridView _gridRegistered = new();
    private readonly DataGridView _gridAvailable = new();
    private readonly TextBox _txtAvailableSearch = new();
    private readonly Label _lblRegisteredTitle = new();
    private Panel _registrationActionsBar = null!;

    public event EventHandler? BackRequested;
    public event EventHandler? DataChanged;

    public TournamentWorkspaceControl(
        PlayerRepository playerRepo,
        TournamentRepository tournamentRepo,
        MatchRepository matchRepo,
        StatisticsRepository statsRepo,
        SingleEliminationService bracketService)
    {
        _playerRepo = playerRepo;
        _tournamentRepo = tournamentRepo;
        _matchRepo = matchRepo;
        _statsRepo = statsRepo;
        _bracketService = bracketService;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBg;
        Font = AppTheme.RegularFont;

        BuildLayout();
    }

    public void LoadTournament(int tournamentId, bool autoSelectTab = true)
    {
        _tournamentId = tournamentId;
        RefreshWorkspace();

        if (autoSelectTab && _tournament != null)
        {
            _tabs.SelectedTab = _tournament.Status == TournamentStatus.Registration
                ? _tabParticipants
                : _tabBracket;
        }
    }

    private void BuildLayout()
    {
        // Верхняя панель турнира
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 114,
            BackColor = Color.White,
            Padding = new Padding(20, 12, 20, 10)
        };
        headerPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderColor);
            e.Graphics.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
        };

        var btnBack = AppTheme.CreateSecondaryButton("← Все турниры", 136, 30);
        btnBack.Location = new Point(20, 12);
        btnBack.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);

        _lblStatusBadge.Font = AppTheme.SmallBoldFont;
        _lblStatusBadge.AutoSize = true;
        _lblStatusBadge.Padding = new Padding(10, 4, 10, 4);
        _lblStatusBadge.Location = new Point(168, 15);

        _lblTitle.Font = AppTheme.TitleFont;
        _lblTitle.ForeColor = AppTheme.TextPrimary;
        _lblTitle.Location = new Point(18, 48);
        _lblTitle.AutoSize = true;

        _lblMeta.Font = AppTheme.RegularFont;
        _lblMeta.ForeColor = AppTheme.TextSecondary;
        _lblMeta.Location = new Point(20, 82);
        _lblMeta.AutoSize = true;

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0),
            BackColor = Color.Transparent
        };

        _btnStartBracket = AppTheme.CreateSuccessButton("Сформировать сетку и начать", 238, 34);
        _btnStartBracket.Margin = new Padding(6, 0, 0, 0);
        _btnStartBracket.Click += OnStartTournamentClick;

        _btnExportPng = AppTheme.CreateSecondaryButton("Сохранить сетку в PNG", 185, 34);
        _btnExportPng.Margin = new Padding(6, 0, 0, 0);
        _btnExportPng.Click += OnExportPngClick;

        _btnSettings = AppTheme.CreateSecondaryButton("Настройки", 115, 34);
        _btnSettings.Margin = new Padding(6, 0, 0, 0);
        _btnSettings.Click += OnEditSettingsClick;

        _btnResetBracket = AppTheme.CreateDangerButton("Сбросить сетку", 138, 34);
        _btnResetBracket.Margin = new Padding(6, 0, 0, 0);
        _btnResetBracket.Click += OnResetBracketClick;

        actionsFlow.Controls.AddRange(new Control[]
        {
            _btnStartBracket, _btnExportPng, _btnSettings, _btnResetBracket
        });

        headerPanel.Controls.Add(actionsFlow);
        headerPanel.Controls.Add(btnBack);
        headerPanel.Controls.Add(_lblStatusBadge);
        headerPanel.Controls.Add(_lblTitle);
        headerPanel.Controls.Add(_lblMeta);

        // Баннер призёров (отображается только после завершения турнира)
        _podiumBanner.Dock = DockStyle.Top;
        _podiumBanner.Height = 42;
        _podiumBanner.BackColor = Color.FromArgb(254, 249, 195);
        _podiumBanner.Padding = new Padding(22, 10, 22, 8);
        _podiumBanner.Visible = false;
        _podiumBanner.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(250, 204, 21));
            e.Graphics.DrawLine(pen, 0, _podiumBanner.Height - 1, _podiumBanner.Width, _podiumBanner.Height - 1);
        };

        _lblPodiumText.Font = AppTheme.BoldFont;
        _lblPodiumText.ForeColor = Color.FromArgb(113, 63, 18);
        _lblPodiumText.AutoSize = true;
        _lblPodiumText.Location = new Point(22, 11);
        _podiumBanner.Controls.Add(_lblPodiumText);

        // Вкладки рабочего пространства
        _tabs.Dock = DockStyle.Fill;
        _tabs.Font = AppTheme.BoldFont;
        _tabs.Padding = new Point(14, 6);

        BuildBracketTab();
        BuildMatchesTab();
        BuildParticipantsTab();

        _tabs.TabPages.Add(_tabBracket);
        _tabs.TabPages.Add(_tabMatches);
        _tabs.TabPages.Add(_tabParticipants);

        var bodyWrapper = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 12, 18, 18),
            BackColor = AppTheme.PageBg
        };
        bodyWrapper.Controls.Add(_tabs);

        Controls.Add(bodyWrapper);
        Controls.Add(_podiumBanner);
        Controls.Add(headerPanel);
    }

    private void BuildBracketTab()
    {
        _tabBracket.BackColor = Color.White;
        _tabBracket.Padding = new Padding(0);

        var tipBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = AppTheme.SubtleBg,
            Padding = new Padding(14, 8, 14, 6)
        };
        tipBar.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderColor);
            e.Graphics.DrawLine(pen, 0, tipBar.Height - 1, tipBar.Width, tipBar.Height - 1);
        };

        var lblTip = new Label
        {
            Text = "Подсказка: нажмите левой кнопкой мыши на карточку любого готового или сыгранного матча, чтобы ввести или скорректировать счёт.",
            Font = AppTheme.SmallFont,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(14, 9)
        };
        tipBar.Controls.Add(lblTip);

        _bracketCanvas.Dock = DockStyle.Fill;
        _bracketCanvas.MatchClicked += (_, match) => OpenMatchScoreDialog(match);

        _tabBracket.Controls.Add(_bracketCanvas);
        _tabBracket.Controls.Add(tipBar);
    }

    private void BuildMatchesTab()
    {
        _tabMatches.BackColor = Color.White;
        _tabMatches.Padding = new Padding(12);

        var bar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = Color.White
        };

        var lblStage = new Label
        {
            Text = "Фильтр по стадии:",
            Font = AppTheme.SmallBoldFont,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(2, 12),
            AutoSize = true
        };

        _cmbStageFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbStageFilter.Font = AppTheme.RegularFont;
        _cmbStageFilter.SetBounds(130, 8, 220, 28);
        _cmbStageFilter.SelectedIndexChanged += (_, _) =>
        {
            if (!_suppressStageFilterEvent)
                BindMatchesGrid();
        };

        var btnScore = AppTheme.CreatePrimaryButton("Ввести / изменить счёт", 200, 32);
        btnScore.Dock = DockStyle.Right;
        btnScore.Click += (_, _) =>
        {
            if (_gridMatches.SelectedRows.Count == 0 ||
                _gridMatches.SelectedRows[0].DataBoundItem is not MatchGridRow row)
            {
                MessageBox.Show("Выберите матч в таблице.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var match = _currentMatches.FirstOrDefault(m => m.Id == row.MatchId);
            if (match != null)
                OpenMatchScoreDialog(match);
        };

        bar.Controls.Add(btnScore);
        bar.Controls.Add(lblStage);
        bar.Controls.Add(_cmbStageFilter);

        AppTheme.StyleDataGridView(_gridMatches);
        _gridMatches.Dock = DockStyle.Fill;

        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Стадия", DataPropertyName = "StageTitle", Width = 145 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "№", DataPropertyName = "MatchOrder", Width = 50 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Участник 1", DataPropertyName = "Player1Label", Width = 225 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Счёт", DataPropertyName = "ScoreDisplay", Width = 85 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Участник 2", DataPropertyName = "Player2Label", Width = 225 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Статус", DataPropertyName = "StatusText", Width = 150 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Эло", DataPropertyName = "EloText", Width = 95 });
        _gridMatches.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Комментарий",
            DataPropertyName = "Notes",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = 140
        });

        _gridMatches.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0 || _gridMatches.Rows[e.RowIndex].DataBoundItem is not MatchGridRow row)
                return;
            var match = _currentMatches.FirstOrDefault(m => m.Id == row.MatchId);
            if (match != null)
                OpenMatchScoreDialog(match);
        };

        _gridMatches.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0)
                return;
            string prop = _gridMatches.Columns[e.ColumnIndex].DataPropertyName;
            if (prop == "ScoreDisplay")
            {
                e.CellStyle!.Font = AppTheme.BoldFont;
            }
            else if (prop == "StatusText")
            {
                string? val = e.Value?.ToString();
                if (val == MatchStatus.Ready.ToDisplayName())
                {
                    e.CellStyle!.ForeColor = AppTheme.Primary;
                    e.CellStyle.Font = AppTheme.BoldFont;
                }
                else if (val == MatchStatus.Completed.ToDisplayName())
                {
                    e.CellStyle!.ForeColor = Color.FromArgb(22, 101, 52);
                }
                else
                {
                    e.CellStyle!.ForeColor = AppTheme.TextMuted;
                }
            }
        };

        _tabMatches.Controls.Add(_gridMatches);
        _tabMatches.Controls.Add(bar);
    }

    private void BuildParticipantsTab()
    {
        _tabParticipants.BackColor = Color.White;
        _tabParticipants.Padding = new Padding(10);

        _splitParticipants.Dock = DockStyle.Fill;
        _splitParticipants.SplitterWidth = 8;
        _splitParticipants.SplitterDistance = 540;

        // Левая часть: заявленные участники турнира
        var leftHeader = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Color.White };
        _lblRegisteredTitle.Font = AppTheme.SectionFont;
        _lblRegisteredTitle.ForeColor = AppTheme.TextPrimary;
        _lblRegisteredTitle.Location = new Point(4, 9);
        _lblRegisteredTitle.AutoSize = true;

        _registrationActionsBar = new Panel
        {
            Dock = DockStyle.Right,
            Width = 290,
            BackColor = Color.White
        };

        var btnProfile = AppTheme.CreateSecondaryButton("Профиль игрока", 136, 30);
        btnProfile.Location = new Point(4, 6);
        btnProfile.Click += (_, _) => OpenSelectedParticipantProfile();

        var btnRemove = AppTheme.CreateDangerButton("Убрать из заявки", 142, 30);
        btnRemove.Name = "btnRemoveFromRoster";
        btnRemove.Location = new Point(146, 6);
        btnRemove.Click += OnRemoveParticipantClick;

        _registrationActionsBar.Controls.Add(btnProfile);
        _registrationActionsBar.Controls.Add(btnRemove);

        leftHeader.Controls.Add(_registrationActionsBar);
        leftHeader.Controls.Add(_lblRegisteredTitle);

        AppTheme.StyleDataGridView(_gridRegistered);
        _gridRegistered.Dock = DockStyle.Fill;
        _gridRegistered.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Посев", DataPropertyName = "SeedText", Width = 70 });
        _gridRegistered.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Участник",
            DataPropertyName = "PlayerName",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = 180
        });
        _gridRegistered.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Старт. Эло", DataPropertyName = "RatingAtStart", Width = 95 });
        _gridRegistered.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Тек. Эло", DataPropertyName = "CurrentRating", Width = 90 });
        _gridRegistered.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Итоговое место", DataPropertyName = "FinalPlaceText", Width = 145 });

        _gridRegistered.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                OpenSelectedParticipantProfile();
        };

        _splitParticipants.Panel1.Controls.Add(_gridRegistered);
        _splitParticipants.Panel1.Controls.Add(leftHeader);

        // Правая часть (видна на этапе регистрации): база доступных игроков
        var rightHeader = new Panel { Dock = DockStyle.Top, Height = 82, BackColor = Color.White };
        var lblAvail = new Label
        {
            Text = "Доступные игроки для добавления в заявку",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(4, 8),
            AutoSize = true
        };

        _txtAvailableSearch.PlaceholderText = "Поиск игрока...";
        _txtAvailableSearch.Font = AppTheme.RegularFont;
        _txtAvailableSearch.SetBounds(4, 42, 175, 28);
        _txtAvailableSearch.TextChanged += (_, _) => BindParticipantsGrids();

        var btnAddSelected = AppTheme.CreatePrimaryButton("+ В заявку", 105, 30);
        btnAddSelected.Location = new Point(186, 41);
        btnAddSelected.Click += OnAddSelectedAvailablePlayer;

        var btnAddAll = AppTheme.CreateSecondaryButton("Всех", 64, 30);
        btnAddAll.Location = new Point(296, 41);
        btnAddAll.Click += OnAddAllAvailablePlayers;

        var btnQuickCreate = AppTheme.CreateSecondaryButton("+ Новый игрок", 122, 30);
        btnQuickCreate.Location = new Point(365, 41);
        btnQuickCreate.Click += OnQuickCreatePlayer;

        rightHeader.Controls.AddRange(new Control[]
        {
            lblAvail, _txtAvailableSearch, btnAddSelected, btnAddAll, btnQuickCreate
        });

        AppTheme.StyleDataGridView(_gridAvailable);
        _gridAvailable.Dock = DockStyle.Fill;
        _gridAvailable.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "ФИО / Никнейм (двойной клик — добавить)",
            DataPropertyName = "DisplayName",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = 190
        });
        _gridAvailable.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Рейтинг", DataPropertyName = "Rating", Width = 90 });

        _gridAvailable.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                OnAddSelectedAvailablePlayer(this, EventArgs.Empty);
        };

        _splitParticipants.Panel2.Controls.Add(_gridAvailable);
        _splitParticipants.Panel2.Controls.Add(rightHeader);

        _tabParticipants.Controls.Add(_splitParticipants);
    }

    public void RefreshWorkspace()
    {
        _tournament = _tournamentRepo.GetById(_tournamentId);
        if (_tournament == null)
            return;

        _lblTitle.Text = _tournament.Name;
        ApplyStatusBadge(_tournament.Status);

        string discipline = string.IsNullOrWhiteSpace(_tournament.Discipline) ? "Без дисциплины" : _tournament.Discipline;
        string location = string.IsNullOrWhiteSpace(_tournament.Location) ? "Локально" : _tournament.Location;
        string ratingInfo = _tournament.UpdatePlayerRatings ? "Рейтинг Эло: ВКЛ" : "Рейтинг Эло: ВЫКЛ";
        _lblMeta.Text =
            $"{discipline}  •  {location}  •  Дата: {_tournament.StartDate:dd.MM.yyyy}  •  " +
            $"Посев: {_tournament.SeedingMode.ToDisplayName()}  •  Участников: {_tournament.ParticipantCount}  •  {ratingInfo}";

        bool isRegistration = _tournament.Status == TournamentStatus.Registration;
        _btnStartBracket.Visible = isRegistration;
        _btnExportPng.Visible = !isRegistration;
        _btnResetBracket.Visible = !isRegistration;

        if (_tournament.Status == TournamentStatus.Completed && !string.IsNullOrWhiteSpace(_tournament.WinnerName))
        {
            string second = string.IsNullOrWhiteSpace(_tournament.RunnerUpName) ? "—" : _tournament.RunnerUpName;
            string third = string.IsNullOrWhiteSpace(_tournament.ThirdPlaceName) ? "" : $"     3 место: {_tournament.ThirdPlaceName}";
            _lblPodiumText.Text = $"Итоги турнира —  1 место: {_tournament.WinnerName}     2 место: {second}{third}";
            _podiumBanner.Visible = true;
        }
        else
        {
            _podiumBanner.Visible = false;
        }

        // Обновляем сетку и таблицу матчей
        _currentMatches = _matchRepo.GetByTournament(_tournamentId);
        _bracketCanvas.SetMatches(_currentMatches);
        RebuildStageFilter();
        BindMatchesGrid();

        // Обновляем вкладку участников
        _splitParticipants.Panel2Collapsed = !isRegistration;
        var btnRemove = _registrationActionsBar.Controls["btnRemoveFromRoster"];
        if (btnRemove != null)
            btnRemove.Visible = isRegistration;

        BindParticipantsGrids();
    }

    private void ApplyStatusBadge(TournamentStatus status)
    {
        _lblStatusBadge.Text = status.ToDisplayName().ToUpperInvariant();
        switch (status)
        {
            case TournamentStatus.Registration:
                _lblStatusBadge.BackColor = AppTheme.WarningLight;
                _lblStatusBadge.ForeColor = Color.FromArgb(146, 64, 14);
                break;
            case TournamentStatus.InProgress:
                _lblStatusBadge.BackColor = Color.FromArgb(219, 234, 254);
                _lblStatusBadge.ForeColor = Color.FromArgb(30, 64, 175);
                break;
            case TournamentStatus.Completed:
                _lblStatusBadge.BackColor = AppTheme.SuccessLight;
                _lblStatusBadge.ForeColor = Color.FromArgb(22, 101, 52);
                break;
        }
    }

    private void RebuildStageFilter()
    {
        _suppressStageFilterEvent = true;
        string? prev = _cmbStageFilter.SelectedItem?.ToString();

        _cmbStageFilter.Items.Clear();
        _cmbStageFilter.Items.Add("Все стадии");

        var mainMatches = _currentMatches.Where(m => !m.IsThirdPlaceMatch).ToList();
        if (mainMatches.Count > 0)
        {
            int totalRounds = mainMatches.Max(m => m.RoundNumber);
            for (int r = 1; r <= totalRounds; r++)
            {
                _cmbStageFilter.Items.Add(Match.GetRoundTitle(r, totalRounds, false));
            }
            if (_currentMatches.Any(m => m.IsThirdPlaceMatch))
            {
                _cmbStageFilter.Items.Add(Match.GetRoundTitle(totalRounds, totalRounds, true));
            }
        }

        int idx = prev != null ? _cmbStageFilter.Items.IndexOf(prev) : 0;
        _cmbStageFilter.SelectedIndex = idx >= 0 ? idx : 0;
        _suppressStageFilterEvent = false;
    }

    private void BindMatchesGrid()
    {
        var mainMatches = _currentMatches.Where(m => !m.IsThirdPlaceMatch).ToList();
        int totalRounds = mainMatches.Count > 0 ? mainMatches.Max(m => m.RoundNumber) : 1;
        string? stageFilter = _cmbStageFilter.SelectedIndex > 0 ? _cmbStageFilter.SelectedItem?.ToString() : null;

        var rows = _currentMatches
            .Select(m =>
            {
                string stage = Match.GetRoundTitle(m.RoundNumber, totalRounds, m.IsThirdPlaceMatch);
                string elo = m.Status == MatchStatus.Completed && (m.RatingDelta1 != 0 || m.RatingDelta2 != 0)
                    ? $"{FormatSigned(m.RatingDelta1)} / {FormatSigned(m.RatingDelta2)}"
                    : "—";

                return new MatchGridRow
                {
                    MatchId = m.Id,
                    StageTitle = stage,
                    MatchOrder = m.MatchOrder,
                    Player1Label = m.GetPlayer1Label(shortFormat: false),
                    ScoreDisplay = m.ScoreDisplay,
                    Player2Label = m.GetPlayer2Label(shortFormat: false),
                    StatusText = m.Status.ToDisplayName(),
                    EloText = elo,
                    Notes = m.Notes
                };
            })
            .Where(r => stageFilter == null || r.StageTitle == stageFilter)
            .ToList();

        _gridMatches.DataSource = rows;
    }

    private static string FormatSigned(int n) => n > 0 ? $"+{n}" : n.ToString();

    private void BindParticipantsGrids()
    {
        var participants = _tournamentRepo.GetParticipants(_tournamentId);
        bool isCompletedOrActive = _tournament?.Status != TournamentStatus.Registration;

        if (isCompletedOrActive)
        {
            participants = participants
                .OrderBy(p => p.FinalPlace ?? 999)
                .ThenBy(p => p.SeedNumber)
                .ToList();
        }

        _lblRegisteredTitle.Text = $"Заявленные участники ({participants.Count})";

        var regRows = participants.Select(p => new RegisteredParticipantRow
        {
            PlayerId = p.PlayerId,
            SeedText = p.SeedNumber > 0 ? $"#{p.SeedNumber}" : "—",
            PlayerName = p.PlayerDisplayName,
            RatingAtStart = p.RatingAtStart,
            CurrentRating = p.CurrentPlayerRating,
            FinalPlaceText = FormatPlace(p.FinalPlace, _tournament?.Status ?? TournamentStatus.Registration)
        }).ToList();

        _gridRegistered.DataSource = regRows;

        if (_tournament?.Status == TournamentStatus.Registration)
        {
            var registeredIds = participants.Select(p => p.PlayerId).ToHashSet();
            var available = _playerRepo.GetAll(_txtAvailableSearch.Text, activeOnly: true)
                .Where(p => !registeredIds.Contains(p.Id))
                .ToList();

            _gridAvailable.DataSource = available;
        }
    }

    private static string FormatPlace(int? place, TournamentStatus status) => place switch
    {
        1 => "1 место (Победитель)",
        2 => "2 место (Финалист)",
        3 => "3 место",
        4 => "4 место",
        int p when p > 4 => $"Выбыл (топ-{p - 1 + (p - 1)})" switch { _ => $"Места {p}–{(p - 1) * 2}" },
        _ => status == TournamentStatus.Registration ? "Заявлен" : "В игре"
    };

    private void OpenMatchScoreDialog(Match match)
    {
        if (match.Status == MatchStatus.Bye)
        {
            MessageBox.Show("Это технический автопроход (BYE). Ввод счёта не требуется.",
                "Автопроход", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (match.Player1Id == null || match.Player2Id == null)
        {
            MessageBox.Show("Участники этого матча ещё не определены — сначала завершите предыдущие матчи сетки.",
                "Ожидание соперников", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int totalRounds = _currentMatches.Where(m => !m.IsThirdPlaceMatch).DefaultIfEmpty().Max(m => m?.RoundNumber ?? 1);
        string stageTitle = Match.GetRoundTitle(match.RoundNumber, totalRounds, match.IsThirdPlaceMatch);

        using var dlg = new MatchScoreDialog(match, stageTitle);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            if (dlg.IsResetRequested)
            {
                _bracketService.ResetMatchResult(match.Id);
            }
            else
            {
                _bracketService.RecordMatchResult(match.Id, dlg.Score1, dlg.Score2, dlg.MatchNotes);
            }

            RefreshWorkspace();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Невозможно обновить матч", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnStartTournamentClick(object? sender, EventArgs e)
    {
        if (_tournament == null)
            return;

        var participants = _tournamentRepo.GetParticipants(_tournamentId);
        if (participants.Count < SingleEliminationService.MinParticipants)
        {
            MessageBox.Show(
                $"Добавьте минимум {SingleEliminationService.MinParticipants} участников на вкладке «Участники и посев» перед формированием сетки.",
                "Недостаточно участников",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _tabs.SelectedTab = _tabParticipants;
            return;
        }

        int bracketSize = SingleEliminationService.NextPowerOfTwo(participants.Count);
        int byes = bracketSize - participants.Count;
        string byeNote = byes > 0
            ? $"\nРазмер сетки: {bracketSize} (автопроходов BYE для верхних сеяных: {byes})."
            : $"\nПолная сетка на {bracketSize} участников без автопроходов.";

        var confirm = MessageBox.Show(
            $"Сформировать олимпийскую сетку для {participants.Count} участников и начать турнир?{byeNote}",
            "Запуск турнира",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            _bracketService.StartTournamentAndGenerateBracket(_tournamentId);
            RefreshWorkspace();
            _tabs.SelectedTab = _tabBracket;
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка генерации сетки", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnExportPngClick(object? sender, EventArgs e)
    {
        if (_tournament == null)
            return;

        using var sfd = new SaveFileDialog
        {
            Title = "Сохранить турнирную сетку в PNG",
            Filter = "Изображение PNG (*.png)|*.png",
            FileName = $"Сетка_{SanitizeFileName(_tournament.Name)}.png"
        };

        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                _bracketCanvas.ExportToPng(sfd.FileName);
                MessageBox.Show($"Сетка успешно сохранена:\n{sfd.FileName}",
                    "Экспорт завершён", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка сохранения PNG", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }

    private void OnEditSettingsClick(object? sender, EventArgs e)
    {
        if (_tournament == null)
            return;

        using var dlg = new TournamentEditDialog(_tournament);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                _tournamentRepo.UpdateMetadata(dlg.ResultTournament);
                RefreshWorkspace();
                DataChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка сохранения", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void OnResetBracketClick(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            "Сбросить всю турнирную сетку, отменить результаты матчей этого турнира (включая изменения рейтинга Эло) и вернуть турнир на этап регистрации участников?",
            "Подтверждение сброса сетки",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            _bracketService.ResetBracketToRegistration(_tournamentId);
            RefreshWorkspace();
            _tabs.SelectedTab = _tabParticipants;
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка сброса сетки", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnAddSelectedAvailablePlayer(object? sender, EventArgs e)
    {
        if (_gridAvailable.SelectedRows.Count == 0 ||
            _gridAvailable.SelectedRows[0].DataBoundItem is not Player player)
            return;

        try
        {
            _tournamentRepo.AddParticipant(_tournamentId, player.Id);
            RefreshWorkspace();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка заявки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnAddAllAvailablePlayers(object? sender, EventArgs e)
    {
        if (_gridAvailable.DataSource is not List<Player> available || available.Count == 0)
            return;

        var currentCount = _tournamentRepo.GetParticipants(_tournamentId).Count;
        int remainingSlots = SingleEliminationService.MaxParticipants - currentCount;
        if (remainingSlots <= 0)
        {
            MessageBox.Show($"Достигнут максимум участников ({SingleEliminationService.MaxParticipants}).",
                "Лимит заявки", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        foreach (var p in available.Take(remainingSlots))
        {
            _tournamentRepo.AddParticipant(_tournamentId, p.Id);
        }

        RefreshWorkspace();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnQuickCreatePlayer(object? sender, EventArgs e)
    {
        using var dlg = new PlayerEditDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                int newPlayerId = _playerRepo.Add(dlg.ResultPlayer);
                _tournamentRepo.AddParticipant(_tournamentId, newPlayerId);
                RefreshWorkspace();
                DataChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка создания участника", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void OnRemoveParticipantClick(object? sender, EventArgs e)
    {
        if (_gridRegistered.SelectedRows.Count == 0 ||
            _gridRegistered.SelectedRows[0].DataBoundItem is not RegisteredParticipantRow row)
            return;

        try
        {
            _tournamentRepo.RemoveParticipant(_tournamentId, row.PlayerId);
            RefreshWorkspace();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка удаления из заявки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenSelectedParticipantProfile()
    {
        if (_gridRegistered.SelectedRows.Count == 0 ||
            _gridRegistered.SelectedRows[0].DataBoundItem is not RegisteredParticipantRow row)
        {
            MessageBox.Show("Выберите участника в списке.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new PlayerProfileDialog(row.PlayerId, _playerRepo, _statsRepo);
        dlg.ShowDialog(this);
    }

    private sealed class MatchGridRow
    {
        public int MatchId { get; init; }
        public string StageTitle { get; init; } = string.Empty;
        public int MatchOrder { get; init; }
        public string Player1Label { get; init; } = string.Empty;
        public string ScoreDisplay { get; init; } = string.Empty;
        public string Player2Label { get; init; } = string.Empty;
        public string StatusText { get; init; } = string.Empty;
        public string EloText { get; init; } = string.Empty;
        public string Notes { get; init; } = string.Empty;
    }

    private sealed class RegisteredParticipantRow
    {
        public int PlayerId { get; init; }
        public string SeedText { get; init; } = string.Empty;
        public string PlayerName { get; init; } = string.Empty;
        public int RatingAtStart { get; init; }
        public int CurrentRating { get; init; }
        public string FinalPlaceText { get; init; } = string.Empty;
    }
}
