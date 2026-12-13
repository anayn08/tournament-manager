using TournamentManager.Data;
using TournamentManager.Services;
using TournamentManager.UI.Views;

namespace TournamentManager.UI;

/// <summary>
/// Главное окно приложения «Турнирный менеджер» (рабочее место организатора).
/// </summary>
public class MainForm : Form
{
    private readonly DatabaseContext _db;
    private readonly DemoDataSeeder _seeder;

    private readonly TournamentsView _tournamentsView;
    private readonly PlayersView _playersView;
    private readonly StatisticsView _statisticsView;

    private readonly Panel _contentHost = new();
    private Button _navTournaments = null!;
    private Button _navPlayers = null!;
    private Button _navStatistics = null!;

    public MainForm(
        DatabaseContext db,
        PlayerRepository playerRepo,
        TournamentRepository tournamentRepo,
        MatchRepository matchRepo,
        StatisticsRepository statsRepo,
        SingleEliminationService bracketService,
        DemoDataSeeder seeder)
    {
        _db = db;
        _seeder = seeder;

        Text = "Турнирный менеджер — АРМ Организатора (SQLite, Офлайн)";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1120, 680);
        Size = new Size(1280, 780);
        BackColor = AppTheme.PageBg;
        Font = AppTheme.RegularFont;

        _tournamentsView = new TournamentsView(playerRepo, tournamentRepo, matchRepo, statsRepo, bracketService);
        _playersView = new PlayersView(playerRepo, statsRepo);
        _statisticsView = new StatisticsView(playerRepo, tournamentRepo, statsRepo);

        _tournamentsView.DataChanged += (_, _) =>
        {
            _playersView.RefreshData();
            _statisticsView.RefreshData();
        };
        _playersView.DataChanged += (_, _) =>
        {
            _tournamentsView.RefreshData();
            _statisticsView.RefreshData();
        };

        BuildShellLayout();
        ActivateSection(_navTournaments, _tournamentsView);
    }

    private void BuildShellLayout()
    {
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 244,
            BackColor = AppTheme.SidebarBg,
            Padding = new Padding(12, 18, 12, 14)
        };

        var lblBrand = new Label
        {
            Text = "ТУРНИРНЫЙ\nМЕНЕДЖЕР",
            Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(16, 18),
            AutoSize = true
        };

        var lblRole = new Label
        {
            Text = "Режим: Организатор • Офлайн",
            Font = AppTheme.SmallFont,
            ForeColor = AppTheme.SidebarMutedText,
            Location = new Point(17, 72),
            AutoSize = true
        };

        var divider = new Panel
        {
            Location = new Point(14, 102),
            Size = new Size(216, 1),
            BackColor = Color.FromArgb(51, 65, 85)
        };

        _navTournaments = CreateNavButton("Турниры и сетки", 118);
        _navTournaments.Click += (_, _) =>
        {
            _tournamentsView.ShowListMode();
            ActivateSection(_navTournaments, _tournamentsView);
        };

        _navPlayers = CreateNavButton("Участники (Игроки)", 164);
        _navPlayers.Click += (_, _) =>
        {
            _playersView.RefreshData();
            ActivateSection(_navPlayers, _playersView);
        };

        _navStatistics = CreateNavButton("Статистика и история", 210);
        _navStatistics.Click += (_, _) =>
        {
            _statisticsView.RefreshData();
            ActivateSection(_navStatistics, _statisticsView);
        };

        // Нижний блок утилит БД
        var bottomBox = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 128,
            BackColor = AppTheme.SidebarBg
        };

        var btnBackup = CreateUtilityButton("Резервная копия БД (.db)", 8);
        btnBackup.Click += OnBackupDatabaseClick;

        var btnSeed = CreateUtilityButton("Заполнить демо-данными", 48);
        btnSeed.Click += OnSeedDemoDataClick;

        var lblDbStatus = new Label
        {
            Text = "СУБД: SQLite 3 (локальный файл)\nПлатформа: .NET 8 • WinForms",
            Font = new Font("Segoe UI", 8F, FontStyle.Regular),
            ForeColor = AppTheme.SidebarMutedText,
            Location = new Point(6, 90),
            AutoSize = true
        };

        bottomBox.Controls.Add(btnBackup);
        bottomBox.Controls.Add(btnSeed);
        bottomBox.Controls.Add(lblDbStatus);

        sidebar.Controls.Add(lblBrand);
        sidebar.Controls.Add(lblRole);
        sidebar.Controls.Add(divider);
        sidebar.Controls.Add(_navTournaments);
        sidebar.Controls.Add(_navPlayers);
        sidebar.Controls.Add(_navStatistics);
        sidebar.Controls.Add(bottomBox);

        _contentHost.Dock = DockStyle.Fill;
        _contentHost.BackColor = AppTheme.PageBg;
        _contentHost.Controls.Add(_tournamentsView);
        _contentHost.Controls.Add(_playersView);
        _contentHost.Controls.Add(_statisticsView);

        Controls.Add(_contentHost);
        Controls.Add(sidebar);
    }

    private static Button CreateNavButton(string text, int y)
    {
        var btn = new Button
        {
            Text = "  " + text,
            TextAlign = ContentAlignment.MiddleLeft,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.BoldFont,
            ForeColor = AppTheme.SidebarText,
            BackColor = AppTheme.SidebarBg,
            Location = new Point(12, y),
            Size = new Size(220, 40),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = AppTheme.SidebarHover;
        return btn;
    }

    private static Button CreateUtilityButton(string text, int y)
    {
        var btn = new Button
        {
            Text = text,
            TextAlign = ContentAlignment.MiddleCenter,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.SmallBoldFont,
            ForeColor = AppTheme.SidebarText,
            BackColor = Color.FromArgb(39, 52, 73),
            Location = new Point(2, y),
            Size = new Size(216, 33),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(51, 65, 85);
        return btn;
    }

    private void ActivateSection(Button activeButton, UserControl targetView)
    {
        foreach (var btn in new[] { _navTournaments, _navPlayers, _navStatistics })
        {
            bool isSelected = btn == activeButton;
            btn.BackColor = isSelected ? AppTheme.SidebarActive : AppTheme.SidebarBg;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.MouseOverBackColor = isSelected ? AppTheme.PrimaryHover : AppTheme.SidebarHover;
        }

        _tournamentsView.Visible = targetView == _tournamentsView;
        _playersView.Visible = targetView == _playersView;
        _statisticsView.Visible = targetView == _statisticsView;

        if (targetView == _tournamentsView) _tournamentsView.RefreshData();
        else if (targetView == _playersView) _playersView.RefreshData();
        else if (targetView == _statisticsView) _statisticsView.RefreshData();
    }

    private void OnBackupDatabaseClick(object? sender, EventArgs e)
    {
        using var sfd = new SaveFileDialog
        {
            Title = "Сохранить резервную копию базы данных SQLite",
            Filter = "База данных SQLite (*.db)|*.db|Все файлы (*.*)|*.*",
            FileName = $"tournament_manager_backup_{DateTime.Now:yyyyMMdd_HHmm}.db"
        };

        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            _db.BackupTo(sfd.FileName);
            MessageBox.Show($"Резервная копия базы данных успешно сохранена:\n{sfd.FileName}",
                "Резервное копирование", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка резервного копирования", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnSeedDemoDataClick(object? sender, EventArgs e)
    {
        if (!_seeder.IsDatabaseEmpty())
        {
            MessageBox.Show(
                "В базе данных уже есть участники или турниры.\nДемонстрационный набор добавляется только в пустую базу, чтобы не смешивать учебные примеры с вашими данными.",
                "База уже содержит данные",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        try
        {
            _seeder.SeedSampleData();
            _tournamentsView.RefreshData();
            _playersView.RefreshData();
            _statisticsView.RefreshData();
            MessageBox.Show(
                "Демонстрационные данные успешно загружены: 10 игроков и 3 турнира (завершённый, активный с автопроходами BYE и турнир на этапе регистрации).",
                "Демо-данные загружены",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка загрузки демо-данных", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
