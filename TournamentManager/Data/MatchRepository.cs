using Microsoft.Data.Sqlite;
using TournamentManager.Models;

namespace TournamentManager.Data;

/// <summary>
/// Репозиторий матчей турнирной сетки.
/// </summary>
public class MatchRepository
{
    private readonly DatabaseContext _db;

    public MatchRepository(DatabaseContext db)
    {
        _db = db;
    }

    public List<Match> GetByTournament(int tournamentId)
    {
        using var conn = _db.CreateOpenConnection();
        return GetByTournament(conn, null, tournamentId);
    }

    public List<Match> GetByTournament(SqliteConnection conn, SqliteTransaction? tx, int tournamentId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT
                m.Id, m.TournamentId, m.RoundNumber, m.MatchOrder, m.IsThirdPlaceMatch,
                m.Player1Id, m.Player2Id, m.Score1, m.Score2, m.WinnerId, m.Status,
                m.NextMatchId, m.NextMatchSlot, m.LoserNextMatchId, m.LoserNextMatchSlot,
                m.RatingDelta1, m.RatingDelta2, m.ScheduledAt, m.PlayedAt, m.Notes,
                t.Name, t.Discipline,
                p1.FullName, p1.Nickname, tp1.SeedNumber,
                p2.FullName, p2.Nickname, tp2.SeedNumber,
                pw.FullName, pw.Nickname
            FROM Matches m
            INNER JOIN Tournaments t ON t.Id = m.TournamentId
            LEFT JOIN Players p1 ON p1.Id = m.Player1Id
            LEFT JOIN TournamentParticipants tp1 ON tp1.TournamentId = m.TournamentId AND tp1.PlayerId = m.Player1Id
            LEFT JOIN Players p2 ON p2.Id = m.Player2Id
            LEFT JOIN TournamentParticipants tp2 ON tp2.TournamentId = m.TournamentId AND tp2.PlayerId = m.Player2Id
            LEFT JOIN Players pw ON pw.Id = m.WinnerId
            WHERE m.TournamentId = @tid
            ORDER BY m.IsThirdPlaceMatch ASC, m.RoundNumber ASC, m.MatchOrder ASC;
            """;
        cmd.Parameters.AddWithValue("@tid", tournamentId);

        var result = new List<Match>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            result.Add(MapMatch(r));
        }
        return result;
    }

    public Match? GetById(int matchId)
    {
        using var conn = _db.CreateOpenConnection();
        return GetById(conn, null, matchId);
    }

    public Match? GetById(SqliteConnection conn, SqliteTransaction? tx, int matchId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT
                m.Id, m.TournamentId, m.RoundNumber, m.MatchOrder, m.IsThirdPlaceMatch,
                m.Player1Id, m.Player2Id, m.Score1, m.Score2, m.WinnerId, m.Status,
                m.NextMatchId, m.NextMatchSlot, m.LoserNextMatchId, m.LoserNextMatchSlot,
                m.RatingDelta1, m.RatingDelta2, m.ScheduledAt, m.PlayedAt, m.Notes,
                t.Name, t.Discipline,
                p1.FullName, p1.Nickname, tp1.SeedNumber,
                p2.FullName, p2.Nickname, tp2.SeedNumber,
                pw.FullName, pw.Nickname
            FROM Matches m
            INNER JOIN Tournaments t ON t.Id = m.TournamentId
            LEFT JOIN Players p1 ON p1.Id = m.Player1Id
            LEFT JOIN TournamentParticipants tp1 ON tp1.TournamentId = m.TournamentId AND tp1.PlayerId = m.Player1Id
            LEFT JOIN Players p2 ON p2.Id = m.Player2Id
            LEFT JOIN TournamentParticipants tp2 ON tp2.TournamentId = m.TournamentId AND tp2.PlayerId = m.Player2Id
            LEFT JOIN Players pw ON pw.Id = m.WinnerId
            WHERE m.Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", matchId);

        using var r = cmd.ExecuteReader();
        return r.Read() ? MapMatch(r) : null;
    }

    private static Match MapMatch(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        TournamentId = r.GetInt32(1),
        RoundNumber = r.GetInt32(2),
        MatchOrder = r.GetInt32(3),
        IsThirdPlaceMatch = r.GetInt32(4) == 1,
        Player1Id = r.IsDBNull(5) ? null : r.GetInt32(5),
        Player2Id = r.IsDBNull(6) ? null : r.GetInt32(6),
        Score1 = r.IsDBNull(7) ? null : r.GetInt32(7),
        Score2 = r.IsDBNull(8) ? null : r.GetInt32(8),
        WinnerId = r.IsDBNull(9) ? null : r.GetInt32(9),
        Status = (MatchStatus)r.GetInt32(10),
        NextMatchId = r.IsDBNull(11) ? null : r.GetInt32(11),
        NextMatchSlot = r.IsDBNull(12) ? null : r.GetInt32(12),
        LoserNextMatchId = r.IsDBNull(13) ? null : r.GetInt32(13),
        LoserNextMatchSlot = r.IsDBNull(14) ? null : r.GetInt32(14),
        RatingDelta1 = r.GetInt32(15),
        RatingDelta2 = r.GetInt32(16),
        ScheduledAt = DatabaseContext.ParseNullableIsoDate(r.IsDBNull(17) ? null : r.GetValue(17)),
        PlayedAt = DatabaseContext.ParseNullableIsoDate(r.IsDBNull(18) ? null : r.GetValue(18)),
        Notes = r.GetString(19),
        TournamentName = r.GetString(20),
        TournamentDiscipline = r.GetString(21),
        Player1FullName = r.IsDBNull(22) ? null : r.GetString(22),
        Player1Nickname = r.IsDBNull(23) ? null : r.GetString(23),
        Player1Seed = r.IsDBNull(24) ? null : r.GetInt32(24),
        Player2FullName = r.IsDBNull(25) ? null : r.GetString(25),
        Player2Nickname = r.IsDBNull(26) ? null : r.GetString(26),
        Player2Seed = r.IsDBNull(27) ? null : r.GetInt32(27),
        WinnerFullName = r.IsDBNull(28) ? null : r.GetString(28),
        WinnerNickname = r.IsDBNull(29) ? null : r.GetString(29)
    };
}
