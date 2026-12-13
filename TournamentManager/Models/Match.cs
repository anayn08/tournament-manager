namespace TournamentManager.Models;

/// <summary>
/// Матч олимпийской турнирной сетки.
/// </summary>
public class Match
{
    public int Id { get; set; }
    public int TournamentId { get; set; }

    /// <summary>Номер раунда (1 = первый раунд, TotalRounds = финал).</summary>
    public int RoundNumber { get; set; }

    /// <summary>Порядковый номер матча сверху вниз внутри раунда (1..K).</summary>
    public int MatchOrder { get; set; }

    /// <summary>Признак матча за 3-е место.</summary>
    public bool IsThirdPlaceMatch { get; set; }

    public int? Player1Id { get; set; }
    public int? Player2Id { get; set; }

    public int? Score1 { get; set; }
    public int? Score2 { get; set; }

    public int? WinnerId { get; set; }
    public MatchStatus Status { get; set; } = MatchStatus.Pending;

    /// <summary>ID следующего матча, куда проходит победитель.</summary>
    public int? NextMatchId { get; set; }

    /// <summary>Слот в следующем матче (1 = Player1, 2 = Player2).</summary>
    public int? NextMatchSlot { get; set; }

    /// <summary>ID матча за 3-е место (заполняется у полуфиналов).</summary>
    public int? LoserNextMatchId { get; set; }

    /// <summary>Слот в матче за 3-е место (1 или 2).</summary>
    public int? LoserNextMatchSlot { get; set; }

    /// <summary>Изменение рейтинга первого игрока по итогам матча.</summary>
    public int RatingDelta1 { get; set; }

    /// <summary>Изменение рейтинга второго игрока по итогам матча.</summary>
    public int RatingDelta2 { get; set; }

    public DateTime? ScheduledAt { get; set; }
    public DateTime? PlayedAt { get; set; }
    public string Notes { get; set; } = string.Empty;

    // Отображаемые поля из JOIN
    public string? TournamentName { get; set; }
    public string? TournamentDiscipline { get; set; }
    public string? Player1FullName { get; set; }
    public string? Player1Nickname { get; set; }
    public int? Player1Seed { get; set; }
    public string? Player2FullName { get; set; }
    public string? Player2Nickname { get; set; }
    public int? Player2Seed { get; set; }
    public string? WinnerFullName { get; set; }
    public string? WinnerNickname { get; set; }

    public string GetPlayer1Label(bool shortFormat = false)
    {
        if (Player1Id == null)
            return Status == MatchStatus.Bye ? "BYE (нет соперника)" : "Ожидается...";

        return FormatPlayerName(Player1FullName, Player1Nickname, Player1Seed, shortFormat);
    }

    public string GetPlayer2Label(bool shortFormat = false)
    {
        if (Player2Id == null)
            return Status == MatchStatus.Bye ? "BYE (нет соперника)" : "Ожидается...";

        return FormatPlayerName(Player2FullName, Player2Nickname, Player2Seed, shortFormat);
    }

    private static string FormatPlayerName(string? fullName, string? nickname, int? seed, bool shortFormat)
    {
        string baseName;
        if (shortFormat)
        {
            if (!string.IsNullOrWhiteSpace(nickname))
            {
                baseName = nickname;
            }
            else if (!string.IsNullOrWhiteSpace(fullName))
            {
                var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                baseName = parts.Length >= 2 ? $"{parts[0]} {parts[1][0]}." : fullName;
            }
            else
            {
                baseName = "Игрок";
            }
        }
        else
        {
            baseName = string.IsNullOrWhiteSpace(nickname)
                ? (fullName ?? "Игрок")
                : $"{fullName} ({nickname})";
        }

        return seed is > 0 ? $"#{seed} {baseName}" : baseName;
    }

    /// <summary>
    /// Человекочитаемое название стадии (Финал, Полуфинал, 1/4 финала и т.д.).
    /// </summary>
    public static string GetRoundTitle(int roundNumber, int totalRounds, bool isThirdPlaceMatch)
    {
        if (isThirdPlaceMatch)
            return "Матч за 3-е место";

        int diff = totalRounds - roundNumber;
        return diff switch
        {
            0 => "Финал",
            1 => "Полуфинал",
            2 => "1/4 финала",
            3 => "1/8 финала",
            4 => "1/16 финала",
            5 => "1/32 финала",
            _ => $"Раунд {roundNumber}"
        };
    }

    public string ScoreDisplay => Status switch
    {
        MatchStatus.Completed => $"{Score1 ?? 0} : {Score2 ?? 0}",
        MatchStatus.Bye => "АВТО",
        _ => "— : —"
    };
}
