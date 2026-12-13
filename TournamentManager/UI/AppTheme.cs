using System.Reflection;

namespace TournamentManager.UI;

/// <summary>
/// Единая визуальная тема приложения WinForms (цвета, шрифты и стили элементов управления).
/// </summary>
public static class AppTheme
{
    // Цветовая палитра
    public static readonly Color SidebarBg = Color.FromArgb(24, 33, 47);
    public static readonly Color SidebarHover = Color.FromArgb(39, 52, 73);
    public static readonly Color SidebarActive = Color.FromArgb(37, 99, 235);
    public static readonly Color SidebarText = Color.FromArgb(226, 232, 240);
    public static readonly Color SidebarMutedText = Color.FromArgb(148, 163, 184);

    public static readonly Color PageBg = Color.FromArgb(241, 245, 249);
    public static readonly Color CardBg = Color.White;
    public static readonly Color BorderColor = Color.FromArgb(203, 213, 225);
    public static readonly Color SubtleBg = Color.FromArgb(248, 250, 252);

    public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);
    public static readonly Color TextSecondary = Color.FromArgb(71, 85, 105);
    public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

    public static readonly Color Primary = Color.FromArgb(37, 99, 235);
    public static readonly Color PrimaryHover = Color.FromArgb(29, 78, 216);
    public static readonly Color Success = Color.FromArgb(22, 163, 74);
    public static readonly Color SuccessLight = Color.FromArgb(220, 252, 231);
    public static readonly Color Warning = Color.FromArgb(217, 119, 6);
    public static readonly Color WarningLight = Color.FromArgb(254, 243, 199);
    public static readonly Color Danger = Color.FromArgb(220, 38, 38);
    public static readonly Color SecondaryBtnBg = Color.FromArgb(226, 232, 240);

    // Шрифты
    public static readonly Font TitleFont = new("Segoe UI", 15F, FontStyle.Bold);
    public static readonly Font SectionFont = new("Segoe UI", 11.5F, FontStyle.Bold);
    public static readonly Font RegularFont = new("Segoe UI", 9.5F, FontStyle.Regular);
    public static readonly Font BoldFont = new("Segoe UI", 9.5F, FontStyle.Bold);
    public static readonly Font SmallFont = new("Segoe UI", 8.5F, FontStyle.Regular);
    public static readonly Font SmallBoldFont = new("Segoe UI", 8.5F, FontStyle.Bold);
    public static readonly Font KpiValueFont = new("Segoe UI", 17F, FontStyle.Bold);

    public static Button CreateButton(string text, Color bgColor, Color fgColor, int width = 150, int height = 34)
    {
        var btn = new Button
        {
            Text = text,
            BackColor = bgColor,
            ForeColor = fgColor,
            FlatStyle = FlatStyle.Flat,
            Font = BoldFont,
            Size = new Size(width, height),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            AutoSize = false
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    public static Button CreatePrimaryButton(string text, int width = 160, int height = 34) =>
        CreateButton(text, Primary, Color.White, width, height);

    public static Button CreateSuccessButton(string text, int width = 180, int height = 34) =>
        CreateButton(text, Success, Color.White, width, height);

    public static Button CreateDangerButton(string text, int width = 130, int height = 34) =>
        CreateButton(text, Danger, Color.White, width, height);

    public static Button CreateSecondaryButton(string text, int width = 150, int height = 34)
    {
        var btn = CreateButton(text, Color.White, TextPrimary, width, height);
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = BorderColor;
        return btn;
    }

    public static void StyleDataGridView(DataGridView grid)
    {
        EnableDoubleBuffering(grid);

        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(226, 232, 240);
        grid.EnableHeadersVisualStyles = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.AutoGenerateColumns = false;
        grid.Font = RegularFont;

        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.ColumnHeadersHeight = 38;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = SubtleBg,
            ForeColor = TextSecondary,
            SelectionBackColor = SubtleBg,
            SelectionForeColor = TextSecondary,
            Font = BoldFont,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 6, 0)
        };

        grid.RowTemplate.Height = 34;
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White,
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(219, 234, 254),
            SelectionForeColor = Color.FromArgb(30, 58, 138),
            Padding = new Padding(6, 0, 6, 0)
        };

        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(249, 251, 253),
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(219, 234, 254),
            SelectionForeColor = Color.FromArgb(30, 58, 138),
            Padding = new Padding(6, 0, 6, 0)
        };
    }

    public static Panel CreateKpiCard(string title, out Label valueLabel, Color accentColor)
    {
        var card = new Panel
        {
            BackColor = CardBg,
            Size = new Size(195, 76),
            Margin = new Padding(0, 0, 12, 8),
            Padding = new Padding(14, 10, 14, 10)
        };

        card.Paint += (_, e) =>
        {
            using var borderPen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
            using var accentBrush = new SolidBrush(accentColor);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);
        };

        var lblTitle = new Label
        {
            Text = title,
            Font = SmallBoldFont,
            ForeColor = TextMuted,
            Location = new Point(14, 10),
            AutoSize = true
        };

        valueLabel = new Label
        {
            Text = "0",
            Font = KpiValueFont,
            ForeColor = TextPrimary,
            Location = new Point(12, 30),
            AutoSize = true
        };

        card.Controls.Add(lblTitle);
        card.Controls.Add(valueLabel);
        return card;
    }

    public static void EnableDoubleBuffering(Control control)
    {
        typeof(Control)
            .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(control, true, null);
    }
}
