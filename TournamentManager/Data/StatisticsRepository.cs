using TournamentManager.Models;

namespace TournamentManager.Data;

/// <summary>
/// Репозиторий аналитики, статистики участников и истории матчей.
/// </summary>
public class StatisticsRepository
{
    private readonly DatabaseContext _db;

    public StatisticsRepository(DatabaseContext db)
    {
        _db = db;
    }

    public DashboardSummary GetDashboardSummary()
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM Players),
                (SELECT COUNT(*) FROM Players WHERE IsActive = 1),
                (SELECT COUNT(*) FROM Tournaments),
                (SELECT COUNT(*) FROM Tournaments WHERE Status = 1),
                (SELECT COUNT(*) FROM Tournaments WHERE Status = 2),
                (SELECT COUNT(*) FROM Matches WHERE Status = 2);
            """;

        using var r = cmd.ExecuteReader();
        if (!r.Read())
            return new DashboardSummary();

        return new DashboardSummary
        {
            TotalPlayers = r.GetInt32(0),
            ActivePlayers = r.GetInt32(1),
            TotalTournaments = r.GetInt32(2),
            ActiveTournaments = r.GetInt32(3),
            CompletedTournaments = r.GetInt32(4),
            TotalCompletedMatches = r.GetInt32(5)
        };
    }

    /// <summary>
    /// Возвращает сводную таблицу статистики по всем игрокам (с фильтрацией по поисковому запросу).
    /// Учитываются только реально сыгранные матчи (Status = Completed, без технических BYE).
    /// </summary>
    public List<PlayerStatisticsSummary> GetPlayerLeaderboard(string? searchQuery = null, bool activeOnly = false)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();

        var conditions = new List<string>();
        if (activeOnly)
            conditions.Add("p.IsActive = 1");

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            conditions.Add("(LOWER(p.FullName) LIKE @q OR LOWER(p.Nickname) LIKE @q)");
            cmd.Parameters.AddWithValue("@q", $"%{searchQuery.Trim().ToLowerInvariant()}%");
        }

        string whereClause = conditions.Count > 0
            ? "WHERE " + string.Join(" AND ", conditions)
            : string.Empty;

        cmd.CommandText = $"""
            SELECT
                p.Id,
                p.FullName,
                p.Nickname,
                p.Rating,
                p.IsActive,
                (SELECT COUNT(*) FROM TournamentParticipants tp
                 INNER JOIN Tournaments t ON t.Id = tp.TournamentId
                 WHERE tp.PlayerId = p.Id AND t.Status IN (1, 2)) AS TournamentsPlayed,
                (SELECT COUNT(*) FROM Tournaments t
                 WHERE t.WinnerPlayerId = p.Id AND t.Status = 2) AS TournamentsWon,
                (SELECT COUNT(*) FROM Tournaments t
                 WHERE t.Status = 2 AND (t.WinnerPlayerId = p.Id OR t.RunnerUpPlayerId = p.Id OR t.ThirdPlacePlayerId = p.Id)) AS PodiumCount,
                (SELECT COUNT(*) FROM Matches m
                 WHERE m.Status = 2 AND (m.Player1Id = p.Id OR m.Player2Id = p.Id)) AS MatchesPlayed,
                (SELECT COUNT(*) FROM Matches m
                 WHERE m.Status = 2 AND m.WinnerId = p.Id) AS Wins,
                (SELECT COALESCE(SUM(CASE WHEN m.Player1Id = p.Id THEN COALESCE(m.Score1, 0) ELSE COALESCE(m.Score2, 0) END), 0)
                 FROM Matches m
                 WHERE m.Status = 2 AND (m.Player1Id = p.Id OR m.Player2Id = p.Id)) AS PointsScored,
                (SELECT COALESCE(SUM(CASE WHEN m.Player1Id = p.Id THEN COALESCE(m.Score2, 0) ELSE COALESCE(m.Score1, 0) END), 0)
                 FROM Matches m
                 WHERE m.Status = 2 AND (m.Player1Id = p.Id OR m.Player2Id = p.Id)) AS PointsConceded
            FROM Players p
            {whereClause}
            ORDER BY p.Rating DESC, TournamentsWon DESC, Wins DESC, p.FullName ASC;
            """;

        var list = new List<PlayerStatisticsSummary>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            int matchesPlayed = r.GetInt32(8);
            int wins = r.GetInt32(9);
            list.Add(new PlayerStatisticsSummary
            {
                PlayerId = r.GetInt32(0),
                FullName = r.GetString(1),
                Nickname = r.GetString(2),
                CurrentRating = r.GetInt32(3),
                IsActive = r.GetInt32(4) == 1,
                TournamentsPlayed = r.GetInt32(5),
                TournamentsWon = r.GetInt32(6),
                PodiumCount = r.GetInt32(7),
                MatchesPlayed = matchesPlayed,
                Wins = wins,
                Losses = Math.Max(0, matchesPlayed - wins),
                PointsScored = r.GetInt32(10),
                PointsConceded = r.GetInt32(11)
            });
        }
        return list;
    }

    /// <summary>
    /// Возвращает историю завершённых матчей с возможностью фильтрации по игроку, турниру и текстовому поиску.
    /// </summary>
    public List<MatchHistoryItem> GetMatchHistory(int? playerId = null, int? tournamentId = null, string? searchQuery = null)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();

        var conditions = new List<string> { "m.Status = 2" };
        if (playerId.HasValue)
        {
            conditions.Add("(m.Player1Id = @pid OR m.Player2Id = @pid)");
            cmd.Parameters.AddWithValue("@pid", playerId.Value);
        }

        if (tournamentId.HasValue)
        {
            conditions.Add("m.TournamentId = @tid");
            cmd.Parameters.AddWithValue("@tid", tournamentId.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            conditions.Add("""
                (LOWER(t.Name) LIKE @q
                 OR LOWER(t.Discipline) LIKE @q
                 OR LOWER(p1.FullName) LIKE @q
                 OR LOWER(p1.Nickname) LIKE @q
                 OR LOWER(p2.FullName) LIKE @q
                 OR LOWER(p2.Nickname) LIKE @q)
                """);
            cmd.Parameters.AddWithValue("@q", $"%{searchQuery.Trim().ToLowerInvariant()}%");
        }

        cmd.CommandText = $"""
            SELECT
                m.Id,
                m.TournamentId,
                t.Name,
                t.Discipline,
                m.RoundNumber,
                m.IsThirdPlaceMatch,
                (SELECT MAX(m2.RoundNumber) FROM Matches m2 WHERE m2.TournamentId = m.TournamentId AND m2.IsThirdPlaceMatch = 0) AS MaxRound,
                m.PlayedAt,
                m.Player1Id,
                CASE WHEN p1.Nickname != '' THEN p1.FullName || ' (' || p1.Nickname || ')' ELSE p1.FullName END AS P1Name,
                m.Player2Id,
                CASE WHEN p2.Nickname != '' THEN p2.FullName || ' (' || p2.Nickname || ')' ELSE p2.FullName END AS P2Name,
                COALESCE(m.Score1, 0),
                COALESCE(m.Score2, 0),
                m.WinnerId,
                CASE WHEN pw.Nickname != '' THEN pw.FullName || ' (' || pw.Nickname || ')' ELSE pw.FullName END AS WinnerName,
                m.RatingDelta1,
                m.RatingDelta2,
                m.Notes
            FROM Matches m
            INNER JOIN Tournaments t ON t.Id = m.TournamentId
            INNER JOIN Players p1 ON p1.Id = m.Player1Id
            INNER JOIN Players p2 ON p2.Id = m.Player2Id
            INNER JOIN Players pw ON pw.Id = m.WinnerId
            WHERE {string.Join(" AND ", conditions)}
            ORDER BY COALESCE(m.PlayedAt, t.StartDate) DESC, m.Id DESC;
            """;

        var list = new List<MatchHistoryItem>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            int roundNum = r.GetInt32(4);
            bool isThirdPlace = r.GetInt32(5) == 1;
            int maxRound = r.IsDBNull(6) ? roundNum : r.GetInt32(6);

            list.Add(new MatchHistoryItem
            {
                MatchId = r.GetInt32(0),
                TournamentId = r.GetInt32(1),
                TournamentName = r.GetString(2),
                Discipline = r.GetString(3),
                StageName = Match.GetRoundTitle(roundNum, maxRound, isThirdPlace),
                PlayedAt = DatabaseContext.ParseNullableIsoDate(r.IsDBNull(7) ? null : r.GetValue(7)),
                Player1Id = r.GetInt32(8),
                Player1Name = r.GetString(9),
                Player2Id = r.GetInt32(10),
                Player2Name = r.GetString(11),
                Score1 = r.GetInt32(12),
                Score2 = r.GetInt32(13),
                WinnerId = r.GetInt32(14),
                WinnerName = r.GetString(15),
                RatingDelta1 = r.GetInt32(16),
                RatingDelta2 = r.GetInt32(17),
                Notes = r.GetString(18)
            });
        }
        return list;
    }

    /// <summary>
    /// Возвращает список турниров, в которых участвовал конкретный игрок, с его результатами.
    /// </summary>
    public List<PlayerTournamentHistoryItem> GetPlayerTournaments(int playerId)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                t.Id,
                t.Name,
                t.Discipline,
                t.StartDate,
                t.Status,
                tp.SeedNumber,
                tp.RatingAtStart,
                tp.FinalPlace,
                (SELECT COUNT(*) FROM Matches m
                 WHERE m.TournamentId = t.Id AND m.Status = 2 AND m.WinnerId = @pid) AS MatchesWon,
                (SELECT COUNT(*) FROM Matches m
                 WHERE m.TournamentId = t.Id AND m.Status = 2
                   AND (m.Player1Id = @pid OR m.Player2Id = @pid)
                   AND m.WinnerId != @pid) AS MatchesLost
            FROM TournamentParticipants tp
            INNER JOIN Tournaments t ON t.Id = tp.TournamentId
            WHERE tp.PlayerId = @pid
            ORDER BY t.StartDate DESC, t.Id DESC;
            """;
        cmd.Parameters.AddWithValue("@pid", playerId);

        var list = new List<PlayerTournamentHistoryItem>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new PlayerTournamentHistoryItem
            {
                TournamentId = r.GetInt32(0),
                TournamentName = r.GetString(1),
                Discipline = r.GetString(2),
                StartDate = DatabaseContext.ParseIsoDate(r.GetString(3)),
                Status = (TournamentStatus)r.GetInt32(4),
                SeedNumber = r.GetInt32(5),
                RatingAtStart = r.GetInt32(6),
                FinalPlace = r.IsDBNull(7) ? null : r.GetInt32(7),
                MatchesWon = r.GetInt32(8),
                MatchesLost = r.GetInt32(9)
            });
        }
        return list;
    }
}
