using TournamentManager.Data;
using TournamentManager.Models;
using TournamentManager.Services;
using TournamentManager.UI.Dialogs;

namespace TournamentManager.UI.Views;

/// <summary>
/// Экран списка турниров с переходом в рабочее пространство выбранного турнира.
/// </summary>
public class TournamentsView : UserControl
{
    private readonly TournamentRepository _tournamentRepo;
    private readonly Panel _listPanel = new();
    private readonly TournamentWorkspaceControl _workspace;

    private readonly TextBox _txtSearch = new();
    private readonly ComboBox _cmbStatus = new();
    private readonly DataGridView _gridTournaments = new();
    private readonly Label _lblSubtitle = new();

    public event EventHandler? DataChanged;

    public TournamentsView(
        PlayerRepository playerRepo,
        TournamentRepository tournamentRepo,
        MatchRepository matchRepo,
        StatisticsRepository statsRepo,
        SingleEliminationService bracketService)
    {
        _tournamentRepo = tournamentRepo;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBg;
        Font = AppTheme.RegularFont;

        _workspace = new TournamentWorkspaceControl(
            playerRepo, tournamentRepo, matchRepo, statsRepo, bracketService);
        _workspace.Visible = false;
        _workspace.BackRequested += (_, _) => ShowListMode();
        _workspace.DataChanged += (_, _) =>
        {
            RefreshList();
            DataChanged?.Invoke(this, EventArgs.Empty);
        };

        BuildListPanel();

        Controls.Add(_workspace);
        Controls.Add(_listPanel);
    }

    private void BuildListPanel()
    {
        _listPanel.Dock = DockStyle.Fill;
        _listPanel.BackColor = AppTheme.PageBg;

        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 112,
            BackColor = Color.White,
            Padding = new Padding(24, 16, 24, 12)
        };
        headerPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderColor);
            e.Graphics.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = "Турниры (Олимпийская система / Single Elimination)",
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(24, 14),
            AutoSize = true
        };

        _lblSubtitle.Font = AppTheme.RegularFont;
        _lblSubtitle.ForeColor = AppTheme.TextMuted;
        _lblSubtitle.Location = new Point(26, 44);
        _lblSubtitle.AutoSize = true;

        _txtSearch.PlaceholderText = "Поиск по названию, дисциплине, месту...";
        _txtSearch.SetBounds(24, 70, 275, 30);
        _txtSearch.TextChanged += (_, _) => RefreshList();

        _cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbStatus.SetBounds(312, 70, 190, 30);
        _cmbStatus.Items.AddRange(new object[]
        {
            "Все статусы",
            "Регистрация",
            "Идёт турнир",
            "Завершён"
        });
        _cmbStatus.SelectedIndex = 0;
        _cmbStatus.SelectedIndexChanged += (_, _) => RefreshList();

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 48, 0, 0),
            BackColor = Color.Transparent
        };

        var btnCreate = AppTheme.CreatePrimaryButton("+ Новый турнир", 155, 34);
        btnCreate.Margin = new Padding(6, 0, 0, 0);
        btnCreate.Click += OnCreateTournament;

        var btnOpen = AppTheme.CreateSuccessButton("Открыть сетку / заявку", 198, 34);
        btnOpen.Margin = new Padding(6, 0, 0, 0);
        btnOpen.Click += (_, _) => OpenSelectedTournament();

        var btnEdit = AppTheme.CreateSecondaryButton("Настройки", 115, 34);
        btnEdit.Margin = new Padding(6, 0, 0, 0);
        btnEdit.Click += OnEditTournament;

        var btnDelete = AppTheme.CreateDangerButton("Удалить", 105, 34);
        btnDelete.Margin = new Padding(6, 0, 0, 0);
        btnDelete.Click += OnDeleteTournament;

        actionsFlow.Controls.AddRange(new Control[] { btnCreate, btnOpen, btnEdit, btnDelete });

        headerPanel.Controls.Add(actionsFlow);
        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(_lblSubtitle);
        headerPanel.Controls.Add(_txtSearch);
        headerPanel.Controls.Add(_cmbStatus);

        var gridWrapper = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 16, 20, 20),
            BackColor = AppTheme.PageBg
        };

        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(1)
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderColor);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        ConfigureGrid();
        card.Controls.Add(_gridTournaments);
        gridWrapper.Controls.Add(card);

        _listPanel.Controls.Add(gridWrapper);
        _listPanel.Controls.Add(headerPanel);
    }

    private void ConfigureGrid()
    {
        AppTheme.StyleDataGridView(_gridTournaments);
        _gridTournaments.Dock = DockStyle.Fill;

        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Название турнира",
            DataPropertyName = "Name",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = 220
        });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Дисциплина", DataPropertyName = "Discipline", Width = 175 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Дата", DataPropertyName = "DateText", Width = 105 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Статус", DataPropertyName = "StatusText", Width = 125 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Участники", DataPropertyName = "ParticipantCount", Width = 100 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Прогресс матчей", DataPropertyName = "ProgressText", Width = 135 });
        _gridTournaments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Победитель", DataPropertyName = "WinnerText", Width = 210 });

        _gridTournaments.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                OpenSelectedTournament();
        };

        _gridTournaments.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0)
                return;

            string prop = _gridTournaments.Columns[e.ColumnIndex].DataPropertyName;
            if (prop == "Name")
            {
                e.CellStyle!.Font = AppTheme.BoldFont;
            }
            else if (prop == "StatusText")
            {
                string? val = e.Value?.ToString();
                if (val == TournamentStatus.InProgress.ToDisplayName())
                {
                    e.CellStyle!.ForeColor = AppTheme.Primary;
                    e.CellStyle.Font = AppTheme.BoldFont;
                }
                else if (val == TournamentStatus.Completed.ToDisplayName())
                {
                    e.CellStyle!.ForeColor = Color.FromArgb(22, 101, 52);
                }
                else
                {
                    e.CellStyle!.ForeColor = AppTheme.Warning;
                }
            }
            else if (prop == "WinnerText" && e.Value?.ToString() != "—")
            {
                e.CellStyle!.ForeColor = Color.FromArgb(180, 83, 9);
                e.CellStyle.Font = AppTheme.BoldFont;
            }
        };
    }

    public void RefreshData()
    {
        RefreshList();
        if (_workspace.Visible)
        {
            _workspace.RefreshWorkspace();
        }
    }

    public void ShowListMode()
    {
        _workspace.Visible = false;
        _listPanel.Visible = true;
        RefreshList();
    }

    private void RefreshList()
    {
        int? selectedId = GetSelectedTournamentId();

        TournamentStatus? filter = _cmbStatus.SelectedIndex switch
        {
            1 => TournamentStatus.Registration,
            2 => TournamentStatus.InProgress,
            3 => TournamentStatus.Completed,
            _ => null
        };

        var list = _tournamentRepo.GetAll(filter, _txtSearch.Text);
        var rows = list.Select(t => new TournamentGridRow
        {
            Id = t.Id,
            Name = t.Name,
            Discipline = string.IsNullOrWhiteSpace(t.Discipline) ? "—" : t.Discipline,
            DateText = t.StartDate.ToString("dd.MM.yyyy"),
            StatusText = t.Status.ToDisplayName(),
            ParticipantCount = t.ParticipantCount,
            ProgressText = t.Status == TournamentStatus.Registration
                ? "Набор заявки"
                : $"{t.CompletedMatchCount} из {t.TotalPlayableMatchCount}",
            WinnerText = string.IsNullOrWhiteSpace(t.WinnerName) ? "—" : t.WinnerName
        }).ToList();

        _gridTournaments.DataSource = rows;
        _lblSubtitle.Text = $"Найдено турниров: {rows.Count} (двойной щелчок открывает турнирную сетку и управление матчами)";

        if (selectedId.HasValue)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Id == selectedId.Value)
                {
                    _gridTournaments.ClearSelection();
                    _gridTournaments.Rows[i].Selected = true;
                    break;
                }
            }
        }
    }

    private int? GetSelectedTournamentId()
    {
        if (_gridTournaments.SelectedRows.Count == 0)
            return null;
        return (_gridTournaments.SelectedRows[0].DataBoundItem as TournamentGridRow)?.Id;
    }

    private void OpenSelectedTournament()
    {
        int? id = GetSelectedTournamentId();
        if (!id.HasValue)
        {
            MessageBox.Show("Выберите турнир в таблице.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        OpenTournamentWorkspace(id.Value);
    }

    private void OpenTournamentWorkspace(int tournamentId)
    {
        _listPanel.Visible = false;
        _workspace.Visible = true;
        _workspace.LoadTournament(tournamentId, autoSelectTab: true);
    }

    private void OnCreateTournament(object? sender, EventArgs e)
    {
        using var dlg = new TournamentEditDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                int newId = _tournamentRepo.Add(dlg.ResultTournament);
                RefreshList();
                DataChanged?.Invoke(this, EventArgs.Empty);
                OpenTournamentWorkspace(newId);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка создания турнира", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void OnEditTournament(object? sender, EventArgs e)
    {
        int? id = GetSelectedTournamentId();
        if (!id.HasValue)
        {
            MessageBox.Show("Выберите турнир для редактирования.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var existing = _tournamentRepo.GetById(id.Value);
        if (existing == null)
            return;

        using var dlg = new TournamentEditDialog(existing);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                _tournamentRepo.UpdateMetadata(dlg.ResultTournament);
                RefreshList();
                DataChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка сохранения", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void OnDeleteTournament(object? sender, EventArgs e)
    {
        int? id = GetSelectedTournamentId();
        if (!id.HasValue)
        {
            MessageBox.Show("Выберите турнир для удаления.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var existing = _tournamentRepo.GetById(id.Value);
        if (existing == null)
            return;

        var confirm = MessageBox.Show(
            $"Удалить турнир «{existing.Name}» со всеми его матчами?\n(Начисленный в этом турнире рейтинг Эло будет корректно возвращён игрокам).",
            "Подтверждение удаления турнира",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            _tournamentRepo.Delete(existing.Id);
            RefreshList();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка удаления", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private sealed class TournamentGridRow
    {
        public int Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Discipline { get; init; } = string.Empty;
        public string DateText { get; init; } = string.Empty;
        public string StatusText { get; init; } = string.Empty;
        public int ParticipantCount { get; init; }
        public string ProgressText { get; init; } = string.Empty;
        public string WinnerText { get; init; } = string.Empty;
    }
}
