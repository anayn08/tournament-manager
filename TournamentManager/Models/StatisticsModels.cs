namespace TournamentManager.Models;

/// <summary>
/// Сводная статистика игрока по всем турнирам и сыгранным матчам.
/// </summary>
public class PlayerStatisticsSummary
{
    public int PlayerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public int CurrentRating { get; set; }
    public bool IsActive { get; set; }

    public int TournamentsPlayed { get; set; }
    public int TournamentsWon { get; set; }
    public int PodiumCount { get; set; } // Топ-3 (1, 2 или 3 место)

    public int MatchesPlayed { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }

    public int PointsScored { get; set; }
    public int PointsConceded { get; set; }

    public double WinRatePercent => MatchesPlayed > 0
        ? Math.Round(Wins * 100.0 / MatchesPlayed, 1)
        : 0.0;

    public int PointsDiff => PointsScored - PointsConceded;

    public string DisplayName =>
        string.IsNullOrWhiteSpace(Nickname) ? FullName : $"{FullName} ({Nickname})";
}

/// <summary>
/// Запись истории матча для конкретного игрока или общего журнала матчей.
/// </summary>
public class MatchHistoryItem
{
    public int MatchId { get; set; }
    public int TournamentId { get; set; }
    public string TournamentName { get; set; } = string.Empty;
    public string Discipline { get; set; } = string.Empty;
    public string StageName { get; set; } = string.Empty;
    public DateTime? PlayedAt { get; set; }

    public int Player1Id { get; set; }
    public string Player1Name { get; set; } = string.Empty;
    public int Player2Id { get; set; }
    public string Player2Name { get; set; } = string.Empty;

    public int Score1 { get; set; }
    public int Score2 { get; set; }
    public int WinnerId { get; set; }
    public string WinnerName { get; set; } = string.Empty;

    public int RatingDelta1 { get; set; }
    public int RatingDelta2 { get; set; }
    public string Notes { get; set; } = string.Empty;

    public string ScoreText => $"{Score1} : {Score2}";
}

/// <summary>
/// Участие конкретного игрока в турнире (для карточки профиля игрока).
/// </summary>
public class PlayerTournamentHistoryItem
{
    public int TournamentId { get; set; }
    public string TournamentName { get; set; } = string.Empty;
    public string Discipline { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public TournamentStatus Status { get; set; }
    public int SeedNumber { get; set; }
    public int RatingAtStart { get; set; }
    public int? FinalPlace { get; set; }
    public int MatchesWon { get; set; }
    public int MatchesLost { get; set; }

    public string FinalPlaceText => FinalPlace switch
    {
        1 => "1 место (Победитель)",
        2 => "2 место (Финалист)",
        3 => "3 место",
        4 => "4 место",
        int p when p > 4 => $"Топ-{p}",
        _ => Status == TournamentStatus.Completed ? "Участник" : "В процессе"
    };
}

/// <summary>
/// Общие показатели для главного дашборда организатора.
/// </summary>
public class DashboardSummary
{
    public int TotalPlayers { get; set; }
    public int ActivePlayers { get; set; }
    public int TotalTournaments { get; set; }
    public int ActiveTournaments { get; set; }
    public int CompletedTournaments { get; set; }
    public int TotalCompletedMatches { get; set; }
}
