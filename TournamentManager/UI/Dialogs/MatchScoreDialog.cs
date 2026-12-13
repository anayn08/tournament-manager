using TournamentManager.Models;

namespace TournamentManager.UI.Dialogs;

/// <summary>
/// Модальное окно ввода, изменения или сброса результата матча олимпийской сетки.
/// </summary>
public class MatchScoreDialog : Form
{
    private readonly Match _match;
    private readonly NumericUpDown _numScore1 = new();
    private readonly NumericUpDown _numScore2 = new();
    private readonly TextBox _txtNotes = new();

    public int Score1 => (int)_numScore1.Value;
    public int Score2 => (int)_numScore2.Value;
    public string MatchNotes => _txtNotes.Text.Trim();
    public bool IsResetRequested { get; private set; }

    public MatchScoreDialog(Match match, string stageTitle)
    {
        _match = match;

        Text = $"Результат матча — {stageTitle}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(490, 345);
        BackColor = Color.White;
        Font = AppTheme.RegularFont;

        BuildLayout(stageTitle);
    }

    private void BuildLayout(string stageTitle)
    {
        int x = 22;
        int w = 446;

        var lblStage = new Label
        {
            Text = $"{stageTitle}  •  Матч #{_match.MatchOrder}",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(x, 16),
            AutoSize = true
        };
        Controls.Add(lblStage);

        var lblHint = new Label
        {
            Text = "В олимпийской системе ничья не допускается — победитель переходит далее по сетке.",
            Font = AppTheme.SmallFont,
            ForeColor = AppTheme.TextMuted,
            Location = new Point(x, 42),
            AutoSize = true
        };
        Controls.Add(lblHint);

        // Карточка ввода счёта двух участников
        var card = new Panel
        {
            Location = new Point(x, 70),
            Size = new Size(w, 108),
            BackColor = AppTheme.SubtleBg
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderColor);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            e.Graphics.DrawLine(pen, 0, 54, card.Width, 54);
        };

        var lblP1 = new Label
        {
            Text = _match.GetPlayer1Label(shortFormat: false),
            Font = AppTheme.BoldFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(14, 16),
            Size = new Size(320, 24),
            AutoEllipsis = true
        };

        _numScore1.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        _numScore1.Minimum = 0;
        _numScore1.Maximum = 999;
        _numScore1.TextAlign = HorizontalAlignment.Center;
        _numScore1.SetBounds(348, 12, 82, 30);
        _numScore1.Value = _match.Score1 ?? 0;

        var lblP2 = new Label
        {
            Text = _match.GetPlayer2Label(shortFormat: false),
            Font = AppTheme.BoldFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(14, 70),
            Size = new Size(320, 24),
            AutoEllipsis = true
        };

        _numScore2.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        _numScore2.Minimum = 0;
        _numScore2.Maximum = 999;
        _numScore2.TextAlign = HorizontalAlignment.Center;
        _numScore2.SetBounds(348, 66, 82, 30);
        _numScore2.Value = _match.Score2 ?? 0;

        card.Controls.Add(lblP1);
        card.Controls.Add(_numScore1);
        card.Controls.Add(lblP2);
        card.Controls.Add(_numScore2);
        Controls.Add(card);

        var lblNotes = new Label
        {
            Text = "Комментарий к матчу (необязательно)",
            Font = AppTheme.SmallBoldFont,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(x, 190),
            AutoSize = true
        };
        Controls.Add(lblNotes);

        _txtNotes.SetBounds(x, 210, w, 56);
        _txtNotes.Multiline = true;
        _txtNotes.Text = _match.Notes;
        _txtNotes.PlaceholderText = "Например: победа на тай-брейке / техническая победа";
        Controls.Add(_txtNotes);

        if (_match.Status == MatchStatus.Completed)
        {
            var btnReset = AppTheme.CreateDangerButton("Сбросить счёт", 136, 36);
            btnReset.Location = new Point(x, 286);
            btnReset.Click += OnResetClick;
            Controls.Add(btnReset);
        }

        var btnSave = AppTheme.CreatePrimaryButton("Сохранить счёт", 155, 36);
        btnSave.Location = new Point(x + w - 275, 286);
        btnSave.Click += OnSaveClick;

        var btnCancel = AppTheme.CreateSecondaryButton("Отмена", 110, 36);
        btnCancel.Location = new Point(x + w - 110, 286);
        btnCancel.DialogResult = DialogResult.Cancel;

        Controls.Add(btnSave);
        Controls.Add(btnCancel);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        if (_numScore1.Value == _numScore2.Value)
        {
            MessageBox.Show(
                "В олимпийской системе (навылет) матч не может завершиться с равным счётом.\nУкажите победителя.",
                "Недопустимый счёт",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        IsResetRequested = false;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void OnResetClick(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            "Сбросить зафиксированный результат этого матча и откатить начисленный за него рейтинг?",
            "Подтверждение сброса",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
            return;

        IsResetRequested = true;
        DialogResult = DialogResult.OK;
        Close();
    }
}
