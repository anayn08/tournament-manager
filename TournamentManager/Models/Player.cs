namespace TournamentManager.Models;

/// <summary>
/// Одиночный участник (игрок).
/// </summary>
public class Player
{
    public int Id { get; set; }

    /// <summary>ФИО участника.</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Игровой никнейм (необязательно).</summary>
    public string Nickname { get; set; } = string.Empty;

    /// <summary>Текущий рейтинг игрока (по умолчанию 1000).</summary>
    public int Rating { get; set; } = 1000;

    /// <summary>Контактные данные или заметка организатора.</summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>Дата регистрации игрока в базе.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>Признак активности (не в архиве).</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Удобное отображаемое имя для таблиц и турнирной сетки.
    /// </summary>
    public string DisplayName =>
        string.IsNullOrWhiteSpace(Nickname)
            ? FullName
            : $"{FullName} ({Nickname})";

    /// <summary>
    /// Короткое имя для компактных карточек сетки.
    /// </summary>
    public string ShortName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Nickname))
                return Nickname;

            var parts = FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"{parts[0]} {parts[1][0]}.";
            return FullName;
        }
    }

    public override string ToString() => $"{DisplayName} [{Rating}]";
}
