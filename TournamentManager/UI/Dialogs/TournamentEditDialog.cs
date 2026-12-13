using TournamentManager.Models;

namespace TournamentManager.UI.Dialogs;

/// <summary>
/// Модальное окно создания и редактирования настроек турнира.
/// </summary>
public class TournamentEditDialog : Form
{
    private readonly TextBox _txtName = new();
    private readonly ComboBox _cmbDiscipline = new();
    private readonly TextBox _txtLocation = new();
    private readonly DateTimePicker _dtpStartDate = new();
    private readonly ComboBox _cmbSeeding = new();
    private readonly CheckBox _chkThirdPlace = new();
    private readonly CheckBox _chkUpdateRatings = new();
    private readonly TextBox _txtDescription = new();
    private readonly bool _bracketAlreadyStarted;

    public Tournament ResultTournament { get; }

    public TournamentEditDialog(Tournament? existing = null)
    {
        bool isEdit = existing != null;
        _bracketAlreadyStarted = existing != null && existing.Status != TournamentStatus.Registration;

        ResultTournament = existing != null
            ? new Tournament
            {
                Id = existing.Id,
                Name = existing.Name,
                Discipline = existing.Discipline,
                Description = existing.Description,
                Location = existing.Location,
                StartDate = existing.StartDate,
                EndDate = existing.EndDate,
                Status = existing.Status,
                SeedingMode = existing.SeedingMode,
                HasThirdPlaceMatch = existing.HasThirdPlaceMatch,
                UpdatePlayerRatings = existing.UpdatePlayerRatings,
                CreatedAt = existing.CreatedAt
            }
            : new Tournament
            {
                StartDate = DateTime.Today,
                SeedingMode = SeedingMode.ByRating,
                HasThirdPlaceMatch = true,
                UpdatePlayerRatings = true
            };

        Text = isEdit ? "Настройки турнира" : "Создание нового турнира";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(510, 495);
        BackColor = Color.White;
        Font = AppTheme.RegularFont;

        BuildLayout();
        PopulateFields();
    }

    private void BuildLayout()
    {
        int x = 22;
        int w = 466;
        int y = 18;

        var lblHeader = new Label
        {
            Text = Text + " (Олимпийская система)",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(x, y),
            AutoSize = true
        };
        Controls.Add(lblHeader);
        y += 34;

        AddFieldLabel("Название турнира *", x, ref y);
        _txtName.SetBounds(x, y, w, 28);
        _txtName.PlaceholderText = "Например: Кубок колледжа по шахматам 2026";
        Controls.Add(_txtName);
        y += 38;

        AddFieldLabel("Дисциплина / вид спорта", x, ref y);
        _cmbDiscipline.SetBounds(x, y, 240, 28);
        _cmbDiscipline.DropDownStyle = ComboBoxStyle.DropDown;
        _cmbDiscipline.Items.AddRange(new object[]
        {
            "Шахматы",
            "Настольный теннис (1x1)",
            "Теннис",
            "Бадминтон",
            "Киберспорт 1v1",
            "Дартс",
            "Бильярд"
        });
        Controls.Add(_cmbDiscipline);

        var lblDate = new Label
        {
            Text = "Дата проведения",
            Font = AppTheme.SmallBoldFont,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(x + 256, y - 20),
            AutoSize = true
        };
        Controls.Add(lblDate);

        _dtpStartDate.Format = DateTimePickerFormat.Short;
        _dtpStartDate.SetBounds(x + 256, y, 210, 28);
        Controls.Add(_dtpStartDate);
        y += 38;

        AddFieldLabel("Место проведения", x, ref y);
        _txtLocation.SetBounds(x, y, w, 28);
        _txtLocation.PlaceholderText = "Например: Спортзал №1 / Аудитория 304";
        Controls.Add(_txtLocation);
        y += 38;

        AddFieldLabel("Способ посева участников в сетке", x, ref y);
        _cmbSeeding.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbSeeding.SetBounds(x, y, w, 28);
        _cmbSeeding.Items.Add(SeedingMode.ByRating.ToDisplayName());
        _cmbSeeding.Items.Add(SeedingMode.Random.ToDisplayName());
        _cmbSeeding.Items.Add(SeedingMode.RegistrationOrder.ToDisplayName());
        _cmbSeeding.Enabled = !_bracketAlreadyStarted;
        Controls.Add(_cmbSeeding);
        y += 38;

        _chkThirdPlace.Text = "Проводить матч за 3-е место (при 4 и более участниках)";
        _chkThirdPlace.Location = new Point(x, y);
        _chkThirdPlace.AutoSize = true;
        _chkThirdPlace.Enabled = !_bracketAlreadyStarted;
        Controls.Add(_chkThirdPlace);
        y += 28;

        _chkUpdateRatings.Text = "Автоматически обновлять индивидуальный рейтинг игроков (Эло)";
        _chkUpdateRatings.Location = new Point(x, y);
        _chkUpdateRatings.AutoSize = true;
        _chkUpdateRatings.Enabled = !_bracketAlreadyStarted;
        Controls.Add(_chkUpdateRatings);
        y += 32;

        AddFieldLabel("Описание и регламент турнира", x, ref y);
        _txtDescription.Multiline = true;
        _txtDescription.ScrollBars = ScrollBars.Vertical;
        _txtDescription.SetBounds(x, y, w, 68);
        Controls.Add(_txtDescription);
        y += 82;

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
        _txtName.Text = ResultTournament.Name;
        _cmbDiscipline.Text = ResultTournament.Discipline;
        _txtLocation.Text = ResultTournament.Location;
        _dtpStartDate.Value = ResultTournament.StartDate;
        _cmbSeeding.SelectedIndex = (int)ResultTournament.SeedingMode;
        _chkThirdPlace.Checked = ResultTournament.HasThirdPlaceMatch;
        _chkUpdateRatings.Checked = ResultTournament.UpdatePlayerRatings;
        _txtDescription.Text = ResultTournament.Description;
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtName.Text))
        {
            MessageBox.Show("Пожалуйста, введите название турнира.", "Проверка данных",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtName.Focus();
            return;
        }

        ResultTournament.Name = _txtName.Text.Trim();
        ResultTournament.Discipline = _cmbDiscipline.Text.Trim();
        ResultTournament.Location = _txtLocation.Text.Trim();
        ResultTournament.StartDate = _dtpStartDate.Value.Date;
        ResultTournament.SeedingMode = (SeedingMode)Math.Max(0, _cmbSeeding.SelectedIndex);
        ResultTournament.HasThirdPlaceMatch = _chkThirdPlace.Checked;
        ResultTournament.UpdatePlayerRatings = _chkUpdateRatings.Checked;
        ResultTournament.Description = _txtDescription.Text.Trim();

        DialogResult = DialogResult.OK;
        Close();
    }
}
