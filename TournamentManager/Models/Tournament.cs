namespace TournamentManager.Models;

/// <summary>
/// Турнир по олимпийской системе (Single Elimination).
/// </summary>
public class Tournament
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Discipline { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime? EndDate { get; set; }
    public TournamentStatus Status { get; set; } = TournamentStatus.Registration;
    public SeedingMode SeedingMode { get; set; } = SeedingMode.ByRating;
    public bool HasThirdPlaceMatch { get; set; } = true;
    public bool UpdatePlayerRatings { get; set; } = true;

    public int? WinnerPlayerId { get; set; }
    public int? RunnerUpPlayerId { get; set; }
    public int? ThirdPlacePlayerId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Навигационные/вычисляемые поля для отображения в списках
    public int ParticipantCount { get; set; }
    public int CompletedMatchCount { get; set; }
    public int TotalPlayableMatchCount { get; set; }
    public string? WinnerName { get; set; }
    public string? RunnerUpName { get; set; }
    public string? ThirdPlaceName { get; set; }
}

/// <summary>
/// Заявка игрока на конкретный турнир.
/// </summary>
public class TournamentParticipant
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public int PlayerId { get; set; }

    /// <summary>Посевной номер (1..N) после формирования сетки.</summary>
    public int SeedNumber { get; set; }

    /// <summary>Рейтинг игрока на момент старта турнира.</summary>
    public int RatingAtStart { get; set; }

    /// <summary>Итоговое место в турнире (1, 2, 3, 4, 5 и т.д.).</summary>
    public int? FinalPlace { get; set; }

    // Поля игрока из JOIN
    public string PlayerFullName { get; set; } = string.Empty;
    public string PlayerNickname { get; set; } = string.Empty;
    public int CurrentPlayerRating { get; set; }

    public string PlayerDisplayName =>
        string.IsNullOrWhiteSpace(PlayerNickname)
            ? PlayerFullName
            : $"{PlayerFullName} ({PlayerNickname})";
}
