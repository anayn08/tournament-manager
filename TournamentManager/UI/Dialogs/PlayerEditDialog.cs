using TournamentManager.Models;

namespace TournamentManager.UI.Dialogs;

/// <summary>
/// Модальное окно создания и редактирования участника (игрока).
/// </summary>
public class PlayerEditDialog : Form
{
    private readonly TextBox _txtFullName = new();
    private readonly TextBox _txtNickname = new();
    private readonly NumericUpDown _numRating = new();
    private readonly TextBox _txtNotes = new();
    private readonly CheckBox _chkActive = new();

    public Player ResultPlayer { get; }

    public PlayerEditDialog(Player? existing = null)
    {
        bool isEdit = existing != null;
        ResultPlayer = existing != null
            ? new Player
            {
                Id = existing.Id,
                FullName = existing.FullName,
                Nickname = existing.Nickname,
                Rating = existing.Rating,
                Notes = existing.Notes,
                CreatedAt = existing.CreatedAt,
                IsActive = existing.IsActive
            }
            : new Player { Rating = 1000, IsActive = true };

        Text = isEdit ? "Редактирование участника" : "Новый участник";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(460, 385);
        BackColor = Color.White;
        Font = AppTheme.RegularFont;

        BuildLayout();
        PopulateFields();
    }

    private void BuildLayout()
    {
        int x = 22;
        int w = 416;
        int y = 18;

        var lblHeader = new Label
        {
            Text = Text,
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(x, y),
            AutoSize = true
        };
        Controls.Add(lblHeader);
        y += 34;

        AddFieldLabel("ФИО участника *", x, ref y);
        _txtFullName.SetBounds(x, y, w, 28);
        _txtFullName.PlaceholderText = "Например: Иванов Иван Сергеевич";
        Controls.Add(_txtFullName);
        y += 38;

        AddFieldLabel("Никнейм / псевдоним (необязательно)", x, ref y);
        _txtNickname.SetBounds(x, y, 250, 28);
        _txtNickname.PlaceholderText = "Например: Striker";
        Controls.Add(_txtNickname);

        var lblRating = new Label
        {
            Text = "Рейтинг (Эло)",
            Font = AppTheme.SmallBoldFont,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(x + 266, y - 20),
            AutoSize = true
        };
        Controls.Add(lblRating);

        _numRating.SetBounds(x + 266, y, 150, 28);
        _numRating.Minimum = 100;
        _numRating.Maximum = 5000;
        _numRating.Increment = 10;
        Controls.Add(_numRating);
        y += 38;

        AddFieldLabel("Контактные данные / заметка организатора", x, ref y);
        _txtNotes.Multiline = true;
        _txtNotes.ScrollBars = ScrollBars.Vertical;
        _txtNotes.SetBounds(x, y, w, 72);
        Controls.Add(_txtNotes);
        y += 84;

        _chkActive.Text = "Активный участник (доступен для новых заявок)";
        _chkActive.Location = new Point(x, y);
        _chkActive.AutoSize = true;
        Controls.Add(_chkActive);
        y += 38;

        var btnSave = AppTheme.CreatePrimaryButton("Сохранить", 140, 36);
        btnSave.Location = new Point(x + w - 260, y);
        btnSave.Click += OnSaveClick;

        var btnCancel = AppTheme.CreateSecondaryButton("Отмена", 110, 36);
        btnCancel.Location = new Point(x + w - 110, y);
        btnCancel.DialogResult = DialogResult.Cancel;

        Controls.Add(btnSave);
        Controls.Add(btnCancel);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void AddFieldLabel(string text, int x, ref int y)
    {
        var lbl = new Label
        {
            Text = text,
            Font = AppTheme.SmallBoldFont,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(x, y),
            AutoSize = true
        };
        Controls.Add(lbl);
        y += 20;
    }

    private void PopulateFields()
    {
        _txtFullName.Text = ResultPlayer.FullName;
        _txtNickname.Text = ResultPlayer.Nickname;
        _numRating.Value = Math.Clamp(ResultPlayer.Rating, (int)_numRating.Minimum, (int)_numRating.Maximum);
        _txtNotes.Text = ResultPlayer.Notes;
        _chkActive.Checked = ResultPlayer.IsActive;
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtFullName.Text))
        {
            MessageBox.Show("Пожалуйста, укажите ФИО участника.", "Проверка данных",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtFullName.Focus();
            return;
        }

        ResultPlayer.FullName = _txtFullName.Text.Trim();
        ResultPlayer.Nickname = _txtNickname.Text.Trim();
        ResultPlayer.Rating = (int)_numRating.Value;
        ResultPlayer.Notes = _txtNotes.Text.Trim();
        ResultPlayer.IsActive = _chkActive.Checked;

        DialogResult = DialogResult.OK;
        Close();
    }
}
