using Microsoft.Data.Sqlite;
using TournamentManager.Models;

namespace TournamentManager.Data;

/// <summary>
/// Репозиторий турниров и списка заявленных участников.
/// </summary>
public class TournamentRepository
{
    private readonly DatabaseContext _db;

    public TournamentRepository(DatabaseContext db)
    {
        _db = db;
    }

    public List<Tournament> GetAll(TournamentStatus? statusFilter = null, string? searchQuery = null)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();

        var conditions = new List<string>();
        if (statusFilter.HasValue)
        {
            conditions.Add("t.Status = @status");
            cmd.Parameters.AddWithValue("@status", (int)statusFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            conditions.Add("(LOWER(t.Name) LIKE @q OR LOWER(t.Discipline) LIKE @q OR LOWER(t.Location) LIKE @q)");
            cmd.Parameters.AddWithValue("@q", $"%{searchQuery.Trim().ToLowerInvariant()}%");
        }

        string whereClause = conditions.Count > 0
            ? "WHERE " + string.Join(" AND ", conditions)
            : string.Empty;

        cmd.CommandText = $"""
            SELECT
                t.Id, t.Name, t.Discipline, t.Description, t.Location,
                t.StartDate, t.EndDate, t.Status, t.SeedingMode,
                t.HasThirdPlaceMatch, t.UpdatePlayerRatings,
                t.WinnerPlayerId, t.RunnerUpPlayerId, t.ThirdPlacePlayerId, t.CreatedAt,
                (SELECT COUNT(*) FROM TournamentParticipants tp WHERE tp.TournamentId = t.Id) AS ParticipantCount,
                (SELECT COUNT(*) FROM Matches m WHERE m.TournamentId = t.Id AND m.Status = 2) AS CompletedMatches,
                (SELECT COUNT(*) FROM Matches m WHERE m.TournamentId = t.Id AND m.Status != 3) AS PlayableMatches,
                CASE WHEN pw.Nickname != '' THEN pw.FullName || ' (' || pw.Nickname || ')' ELSE pw.FullName END AS WinnerName,
                CASE WHEN pr.Nickname != '' THEN pr.FullName || ' (' || pr.Nickname || ')' ELSE pr.FullName END AS RunnerUpName,
                CASE WHEN pt.Nickname != '' THEN pt.FullName || ' (' || pt.Nickname || ')' ELSE pt.FullName END AS ThirdPlaceName
            FROM Tournaments t
            LEFT JOIN Players pw ON pw.Id = t.WinnerPlayerId
            LEFT JOIN Players pr ON pr.Id = t.RunnerUpPlayerId
            LEFT JOIN Players pt ON pt.Id = t.ThirdPlacePlayerId
            {whereClause}
            ORDER BY
                CASE t.Status WHEN 1 THEN 0 WHEN 0 THEN 1 ELSE 2 END,
                t.StartDate DESC,
                t.Id DESC;
            """;

        var list = new List<Tournament>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(MapTournament(reader));
        }
        return list;
    }

    public Tournament? GetById(int id)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                t.Id, t.Name, t.Discipline, t.Description, t.Location,
                t.StartDate, t.EndDate, t.Status, t.SeedingMode,
                t.HasThirdPlaceMatch, t.UpdatePlayerRatings,
                t.WinnerPlayerId, t.RunnerUpPlayerId, t.ThirdPlacePlayerId, t.CreatedAt,
                (SELECT COUNT(*) FROM TournamentParticipants tp WHERE tp.TournamentId = t.Id) AS ParticipantCount,
                (SELECT COUNT(*) FROM Matches m WHERE m.TournamentId = t.Id AND m.Status = 2) AS CompletedMatches,
                (SELECT COUNT(*) FROM Matches m WHERE m.TournamentId = t.Id AND m.Status != 3) AS PlayableMatches,
                CASE WHEN pw.Nickname != '' THEN pw.FullName || ' (' || pw.Nickname || ')' ELSE pw.FullName END AS WinnerName,
                CASE WHEN pr.Nickname != '' THEN pr.FullName || ' (' || pr.Nickname || ')' ELSE pr.FullName END AS RunnerUpName,
                CASE WHEN pt.Nickname != '' THEN pt.FullName || ' (' || pt.Nickname || ')' ELSE pt.FullName END AS ThirdPlaceName
            FROM Tournaments t
            LEFT JOIN Players pw ON pw.Id = t.WinnerPlayerId
            LEFT JOIN Players pr ON pr.Id = t.RunnerUpPlayerId
            LEFT JOIN Players pt ON pt.Id = t.ThirdPlacePlayerId
            WHERE t.Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", id);

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapTournament(reader) : null;
    }

    public int Add(Tournament tournament)
    {
        ValidateTournament(tournament);

        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Tournaments (
                Name, Discipline, Description, Location, StartDate, EndDate,
                Status, SeedingMode, HasThirdPlaceMatch, UpdatePlayerRatings, CreatedAt
            )
            VALUES (
                @name, @discipline, @description, @location, @startDate, @endDate,
                @status, @seedingMode, @hasThirdPlace, @updateRatings, @createdAt
            );
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("@name", tournament.Name.Trim());
        cmd.Parameters.AddWithValue("@discipline", tournament.Discipline.Trim());
        cmd.Parameters.AddWithValue("@description", tournament.Description.Trim());
        cmd.Parameters.AddWithValue("@location", tournament.Location.Trim());
        cmd.Parameters.AddWithValue("@startDate", DatabaseContext.ToIsoString(tournament.StartDate));
        cmd.Parameters.AddWithValue("@endDate", tournament.EndDate.HasValue
            ? DatabaseContext.ToIsoString(tournament.EndDate.Value)
            : DBNull.Value);
        cmd.Parameters.AddWithValue("@status", (int)tournament.Status);
        cmd.Parameters.AddWithValue("@seedingMode", (int)tournament.SeedingMode);
        cmd.Parameters.AddWithValue("@hasThirdPlace", tournament.HasThirdPlaceMatch ? 1 : 0);
        cmd.Parameters.AddWithValue("@updateRatings", tournament.UpdatePlayerRatings ? 1 : 0);
        cmd.Parameters.AddWithValue("@createdAt", DatabaseContext.ToIsoString(tournament.CreatedAt));

        int id = Convert.ToInt32(cmd.ExecuteScalar());
        tournament.Id = id;
        return id;
    }

    public void UpdateMetadata(Tournament tournament)
    {
        ValidateTournament(tournament);

        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Tournaments
            SET Name                = @name,
                Discipline          = @discipline,
                Description         = @description,
                Location            = @location,
                StartDate           = @startDate,
                SeedingMode         = @seedingMode,
                HasThirdPlaceMatch  = @hasThirdPlace,
                UpdatePlayerRatings = @updateRatings
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", tournament.Id);
        cmd.Parameters.AddWithValue("@name", tournament.Name.Trim());
        cmd.Parameters.AddWithValue("@discipline", tournament.Discipline.Trim());
        cmd.Parameters.AddWithValue("@description", tournament.Description.Trim());
        cmd.Parameters.AddWithValue("@location", tournament.Location.Trim());
        cmd.Parameters.AddWithValue("@startDate", DatabaseContext.ToIsoString(tournament.StartDate));
        cmd.Parameters.AddWithValue("@seedingMode", (int)tournament.SeedingMode);
        cmd.Parameters.AddWithValue("@hasThirdPlace", tournament.HasThirdPlaceMatch ? 1 : 0);
        cmd.Parameters.AddWithValue("@updateRatings", tournament.UpdatePlayerRatings ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public void Delete(int tournamentId)
    {
        using var conn = _db.CreateOpenConnection();
        using var tx = conn.BeginTransaction();

        // Откатим изменения рейтингов, если в турнире уже были сыграны рейтинговые матчи
        using (var revertCmd = conn.CreateCommand())
        {
            revertCmd.Transaction = tx;
            revertCmd.CommandText = """
                SELECT Player1Id, Player2Id, RatingDelta1, RatingDelta2
                FROM Matches
                WHERE TournamentId = @tid AND Status = 2;
                """;
            revertCmd.Parameters.AddWithValue("@tid", tournamentId);

            var adjustments = new List<(int PlayerId, int Delta)>();
            using (var reader = revertCmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (!reader.IsDBNull(0) && reader.GetInt32(2) != 0)
                        adjustments.Add((reader.GetInt32(0), -reader.GetInt32(2)));
                    if (!reader.IsDBNull(1) && reader.GetInt32(3) != 0)
                        adjustments.Add((reader.GetInt32(1), -reader.GetInt32(3)));
                }
            }

            foreach (var (pid, delta) in adjustments)
            {
                using var upd = conn.CreateCommand();
                upd.Transaction = tx;
                upd.CommandText = "UPDATE Players SET Rating = MAX(100, Rating + @d) WHERE Id = @pid;";
                upd.Parameters.AddWithValue("@d", delta);
                upd.Parameters.AddWithValue("@pid", pid);
                upd.ExecuteNonQuery();
            }
        }

        using (var delCmd = conn.CreateCommand())
        {
            delCmd.Transaction = tx;
            delCmd.CommandText = "DELETE FROM Tournaments WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", tournamentId);
            delCmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public List<TournamentParticipant> GetParticipants(int tournamentId)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                tp.Id, tp.TournamentId, tp.PlayerId, tp.SeedNumber, tp.RatingAtStart, tp.FinalPlace,
                p.FullName, p.Nickname, p.Rating
            FROM TournamentParticipants tp
            INNER JOIN Players p ON p.Id = tp.PlayerId
            WHERE tp.TournamentId = @tid
            ORDER BY
                CASE WHEN tp.SeedNumber > 0 THEN tp.SeedNumber ELSE 999999 END ASC,
                p.Rating DESC,
                tp.Id ASC;
            """;
        cmd.Parameters.AddWithValue("@tid", tournamentId);

        var list = new List<TournamentParticipant>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new TournamentParticipant
            {
                Id = r.GetInt32(0),
                TournamentId = r.GetInt32(1),
                PlayerId = r.GetInt32(2),
                SeedNumber = r.GetInt32(3),
                RatingAtStart = r.GetInt32(4),
                FinalPlace = r.IsDBNull(5) ? null : r.GetInt32(5),
                PlayerFullName = r.GetString(6),
                PlayerNickname = r.GetString(7),
                CurrentPlayerRating = r.GetInt32(8)
            });
        }
        return list;
    }

    public void AddParticipant(int tournamentId, int playerId)
    {
        var tournament = GetById(tournamentId)
            ?? throw new InvalidOperationException("Турнир не найден.");

        if (tournament.Status != TournamentStatus.Registration)
            throw new InvalidOperationException("Добавлять участников можно только на этапе регистрации.");

        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO TournamentParticipants (TournamentId, PlayerId, SeedNumber, RatingAtStart)
            SELECT @tid, p.Id, 0, p.Rating
            FROM Players p
            WHERE p.Id = @pid;
            """;
        cmd.Parameters.AddWithValue("@tid", tournamentId);
        cmd.Parameters.AddWithValue("@pid", playerId);
        cmd.ExecuteNonQuery();
    }

    public void RemoveParticipant(int tournamentId, int playerId)
    {
        var tournament = GetById(tournamentId)
            ?? throw new InvalidOperationException("Турнир не найден.");

        if (tournament.Status != TournamentStatus.Registration)
            throw new InvalidOperationException("Удалять участников из заявки можно только до старта сетки.");

        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            DELETE FROM TournamentParticipants
            WHERE TournamentId = @tid AND PlayerId = @pid;
            """;
        cmd.Parameters.AddWithValue("@tid", tournamentId);
        cmd.Parameters.AddWithValue("@pid", playerId);
        cmd.ExecuteNonQuery();
    }

    private static void ValidateTournament(Tournament t)
    {
        if (string.IsNullOrWhiteSpace(t.Name))
            throw new ArgumentException("Название турнира не может быть пустым.");
    }

    private static Tournament MapTournament(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Name = r.GetString(1),
        Discipline = r.GetString(2),
        Description = r.GetString(3),
        Location = r.GetString(4),
        StartDate = DatabaseContext.ParseIsoDate(r.GetString(5)),
        EndDate = DatabaseContext.ParseNullableIsoDate(r.IsDBNull(6) ? null : r.GetValue(6)),
        Status = (TournamentStatus)r.GetInt32(7),
        SeedingMode = (SeedingMode)r.GetInt32(8),
        HasThirdPlaceMatch = r.GetInt32(9) == 1,
        UpdatePlayerRatings = r.GetInt32(10) == 1,
        WinnerPlayerId = r.IsDBNull(11) ? null : r.GetInt32(11),
        RunnerUpPlayerId = r.IsDBNull(12) ? null : r.GetInt32(12),
        ThirdPlacePlayerId = r.IsDBNull(13) ? null : r.GetInt32(13),
        CreatedAt = DatabaseContext.ParseIsoDate(r.GetString(14)),
        ParticipantCount = r.GetInt32(15),
        CompletedMatchCount = r.GetInt32(16),
        TotalPlayableMatchCount = r.GetInt32(17),
        WinnerName = r.IsDBNull(18) ? null : r.GetString(18),
        RunnerUpName = r.IsDBNull(19) ? null : r.GetString(19),
        ThirdPlaceName = r.IsDBNull(20) ? null : r.GetString(20)
    };
}
