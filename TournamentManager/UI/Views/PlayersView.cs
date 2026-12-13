using TournamentManager.Data;
using TournamentManager.Models;
using TournamentManager.UI.Dialogs;

namespace TournamentManager.UI.Views;

/// <summary>
/// Экран управления базой одиночных участников (игроков).
/// </summary>
public class PlayersView : UserControl
{
    private readonly PlayerRepository _playerRepo;
    private readonly StatisticsRepository _statsRepo;

    private readonly TextBox _txtSearch = new();
    private readonly CheckBox _chkActiveOnly = new();
    private readonly DataGridView _gridPlayers = new();
    private readonly Label _lblCount = new();

    public event EventHandler? DataChanged;

    public PlayersView(PlayerRepository playerRepo, StatisticsRepository statsRepo)
    {
        _playerRepo = playerRepo;
        _statsRepo = statsRepo;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBg;
        Font = AppTheme.RegularFont;

        BuildLayout();
    }

    private void BuildLayout()
    {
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
            Text = "Участники турниров (Игроки)",
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(24, 14),
            AutoSize = true
        };

        _lblCount.Font = AppTheme.RegularFont;
        _lblCount.ForeColor = AppTheme.TextMuted;
        _lblCount.Location = new Point(26, 44);
        _lblCount.AutoSize = true;

        _txtSearch.PlaceholderText = "Поиск по ФИО, никнейму или заметке...";
        _txtSearch.SetBounds(24, 70, 290, 30);
        _txtSearch.TextChanged += (_, _) => RefreshData();

        _chkActiveOnly.Text = "Только активные";
        _chkActiveOnly.Location = new Point(328, 74);
        _chkActiveOnly.AutoSize = true;
        _chkActiveOnly.CheckedChanged += (_, _) => RefreshData();

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 48, 0, 0),
            BackColor = Color.Transparent
        };

        var btnAdd = AppTheme.CreatePrimaryButton("+ Добавить игрока", 165, 34);
        btnAdd.Margin = new Padding(6, 0, 0, 0);
        btnAdd.Click += OnAddPlayer;

        var btnProfile = AppTheme.CreateSecondaryButton("Профиль и история", 165, 34);
        btnProfile.Margin = new Padding(6, 0, 0, 0);
        btnProfile.Click += OnOpenProfile;

        var btnEdit = AppTheme.CreateSecondaryButton("Изменить", 115, 34);
        btnEdit.Margin = new Padding(6, 0, 0, 0);
        btnEdit.Click += OnEditPlayer;

        var btnDelete = AppTheme.CreateDangerButton("Удалить", 110, 34);
        btnDelete.Margin = new Padding(6, 0, 0, 0);
        btnDelete.Click += OnDeletePlayer;

        actionsFlow.Controls.Add(btnAdd);
        actionsFlow.Controls.Add(btnProfile);
        actionsFlow.Controls.Add(btnEdit);
        actionsFlow.Controls.Add(btnDelete);

        headerPanel.Controls.Add(actionsFlow);
        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(_lblCount);
        headerPanel.Controls.Add(_txtSearch);
        headerPanel.Controls.Add(_chkActiveOnly);

        var gridContainer = new Panel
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
        card.Controls.Add(_gridPlayers);
        gridContainer.Controls.Add(card);

        Controls.Add(gridContainer);
        Controls.Add(headerPanel);
    }

    private void ConfigureGrid()
    {
        AppTheme.StyleDataGridView(_gridPlayers);
        _gridPlayers.Dock = DockStyle.Fill;

        _gridPlayers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "№", DataPropertyName = "Rank", Width = 55 });
        _gridPlayers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ФИО участника", DataPropertyName = "FullName", Width = 250 });
        _gridPlayers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Никнейм", DataPropertyName = "NicknameDisplay", Width = 140 });
        _gridPlayers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Рейтинг (Эло)", DataPropertyName = "Rating", Width = 125 });
        _gridPlayers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Статус", DataPropertyName = "StatusText", Width = 115 });
        _gridPlayers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Дата добавления", DataPropertyName = "CreatedText", Width = 135 });
        _gridPlayers.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Примечание / контакты",
            DataPropertyName = "Notes",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            MinimumWidth = 180
        });

        _gridPlayers.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                OnOpenProfile(this, EventArgs.Empty);
        };

        _gridPlayers.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0)
                return;

            string prop = _gridPlayers.Columns[e.ColumnIndex].DataPropertyName;
            if (prop == "Rating")
            {
                e.CellStyle!.Font = AppTheme.BoldFont;
                e.CellStyle.ForeColor = AppTheme.Primary;
            }
            else if (prop == "StatusText")
            {
                string? val = e.Value?.ToString();
                e.CellStyle!.ForeColor = val == "Активен" ? Color.FromArgb(22, 101, 52) : AppTheme.TextMuted;
            }
        };
    }

    public void RefreshData()
    {
        int? selectedId = GetSelectedPlayerId();
        var players = _playerRepo.GetAll(_txtSearch.Text, _chkActiveOnly.Checked);

        var rows = players.Select((p, idx) => new PlayerGridRow
        {
            Id = p.Id,
            Rank = idx + 1,
            FullName = p.FullName,
            NicknameDisplay = string.IsNullOrWhiteSpace(p.Nickname) ? "—" : p.Nickname,
            Rating = p.Rating,
            StatusText = p.IsActive ? "Активен" : "Архив",
            CreatedText = p.CreatedAt.ToString("dd.MM.yyyy"),
            Notes = p.Notes
        }).ToList();

        _gridPlayers.DataSource = rows;
        _lblCount.Text = $"Всего найдено участников: {rows.Count} (двойной щелчок по строке открывает профиль и историю матчей)";

        if (selectedId.HasValue)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Id == selectedId.Value)
                {
                    _gridPlayers.ClearSelection();
                    _gridPlayers.Rows[i].Selected = true;
                    break;
                }
            }
        }
    }

    private int? GetSelectedPlayerId()
    {
        if (_gridPlayers.SelectedRows.Count == 0)
            return null;
        return (_gridPlayers.SelectedRows[0].DataBoundItem as PlayerGridRow)?.Id;
    }

    private void OnAddPlayer(object? sender, EventArgs e)
    {
        using var dlg = new PlayerEditDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                _playerRepo.Add(dlg.ResultPlayer);
                RefreshData();
                DataChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка сохранения", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void OnEditPlayer(object? sender, EventArgs e)
    {
        int? id = GetSelectedPlayerId();
        if (!id.HasValue)
        {
            MessageBox.Show("Выберите участника в таблице.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var existing = _playerRepo.GetById(id.Value);
        if (existing == null)
            return;

        using var dlg = new PlayerEditDialog(existing);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                _playerRepo.Update(dlg.ResultPlayer);
                RefreshData();
                DataChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка обновления", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void OnOpenProfile(object? sender, EventArgs e)
    {
        int? id = GetSelectedPlayerId();
        if (!id.HasValue)
        {
            MessageBox.Show("Выберите участника для просмотра его статистики и истории матчей.",
                "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new PlayerProfileDialog(id.Value, _playerRepo, _statsRepo);
        dlg.ShowDialog(this);
    }

    private void OnDeletePlayer(object? sender, EventArgs e)
    {
        int? id = GetSelectedPlayerId();
        if (!id.HasValue)
        {
            MessageBox.Show("Выберите участника для удаления.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var player = _playerRepo.GetById(id.Value);
        if (player == null)
            return;

        var confirm = MessageBox.Show(
            $"Удалить участника «{player.DisplayName}» из базы данных?",
            "Подтверждение удаления",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            _playerRepo.Delete(player.Id);
            RefreshData();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Удаление невозможно", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private sealed class PlayerGridRow
    {
        public int Id { get; init; }
        public int Rank { get; init; }
        public string FullName { get; init; } = string.Empty;
        public string NicknameDisplay { get; init; } = string.Empty;
        public int Rating { get; init; }
        public string StatusText { get; init; } = string.Empty;
        public string CreatedText { get; init; } = string.Empty;
        public string Notes { get; init; } = string.Empty;
    }
}
