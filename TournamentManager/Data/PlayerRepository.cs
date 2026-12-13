using Microsoft.Data.Sqlite;
using TournamentManager.Models;

namespace TournamentManager.Data;

/// <summary>
/// Репозиторий управления участниками (игроками).
/// </summary>
public class PlayerRepository
{
    private readonly DatabaseContext _db;

    public PlayerRepository(DatabaseContext db)
    {
        _db = db;
    }

    public List<Player> GetAll(string? searchQuery = null, bool activeOnly = false)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();

        var conditions = new List<string>();
        if (activeOnly)
            conditions.Add("IsActive = 1");

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            conditions.Add("(LOWER(FullName) LIKE @q OR LOWER(Nickname) LIKE @q OR LOWER(Notes) LIKE @q)");
            cmd.Parameters.AddWithValue("@q", $"%{searchQuery.Trim().ToLowerInvariant()}%");
        }

        string whereClause = conditions.Count > 0
            ? "WHERE " + string.Join(" AND ", conditions)
            : string.Empty;

        cmd.CommandText = $"""
            SELECT Id, FullName, Nickname, Rating, Notes, CreatedAt, IsActive
            FROM Players
            {whereClause}
            ORDER BY Rating DESC, FullName ASC;
            """;

        var result = new List<Player>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(MapPlayer(reader));
        }
        return result;
    }

    public Player? GetById(int id)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, FullName, Nickname, Rating, Notes, CreatedAt, IsActive
            FROM Players
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", id);

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapPlayer(reader) : null;
    }

    public int Add(Player player)
    {
        ValidatePlayer(player);

        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Players (FullName, Nickname, Rating, Notes, CreatedAt, IsActive)
            VALUES (@fullName, @nickname, @rating, @notes, @createdAt, @isActive);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("@fullName", player.FullName.Trim());
        cmd.Parameters.AddWithValue("@nickname", player.Nickname.Trim());
        cmd.Parameters.AddWithValue("@rating", player.Rating);
        cmd.Parameters.AddWithValue("@notes", player.Notes.Trim());
        cmd.Parameters.AddWithValue("@createdAt", DatabaseContext.ToIsoString(player.CreatedAt));
        cmd.Parameters.AddWithValue("@isActive", player.IsActive ? 1 : 0);

        int newId = Convert.ToInt32(cmd.ExecuteScalar());
        player.Id = newId;
        return newId;
    }

    public void Update(Player player)
    {
        ValidatePlayer(player);

        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Players
            SET FullName = @fullName,
                Nickname = @nickname,
                Rating   = @rating,
                Notes    = @notes,
                IsActive = @isActive
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", player.Id);
        cmd.Parameters.AddWithValue("@fullName", player.FullName.Trim());
        cmd.Parameters.AddWithValue("@nickname", player.Nickname.Trim());
        cmd.Parameters.AddWithValue("@rating", player.Rating);
        cmd.Parameters.AddWithValue("@notes", player.Notes.Trim());
        cmd.Parameters.AddWithValue("@isActive", player.IsActive ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public void AdjustRating(SqliteConnection conn, SqliteTransaction tx, int playerId, int delta)
    {
        if (delta == 0)
            return;

        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE Players
            SET Rating = MAX(100, Rating + @delta)
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", playerId);
        cmd.Parameters.AddWithValue("@delta", delta);
        cmd.ExecuteNonQuery();
    }

    public bool HasTournamentHistory(int playerId)
    {
        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT EXISTS(
                SELECT 1 FROM TournamentParticipants WHERE PlayerId = @id
                UNION ALL
                SELECT 1 FROM Matches WHERE Player1Id = @id OR Player2Id = @id
            );
            """;
        cmd.Parameters.AddWithValue("@id", playerId);
        return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
    }

    public void Delete(int playerId)
    {
        if (HasTournamentHistory(playerId))
        {
            throw new InvalidOperationException(
                "Нельзя удалить игрока, который уже участвует или участвовал в турнирах. " +
                "Вместо удаления переведите игрока в архив (снимите флажок «Активен»).");
        }

        using var conn = _db.CreateOpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Players WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", playerId);
        cmd.ExecuteNonQuery();
    }

    private static void ValidatePlayer(Player player)
    {
        if (string.IsNullOrWhiteSpace(player.FullName))
            throw new ArgumentException("ФИО игрока не может быть пустым.");

        if (player.Rating < 0 || player.Rating > 10000)
            throw new ArgumentException("Рейтинг игрока должен находиться в диапазоне от 0 до 10000.");
    }

    private static Player MapPlayer(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        FullName = r.GetString(1),
        Nickname = r.GetString(2),
        Rating = r.GetInt32(3),
        Notes = r.GetString(4),
        CreatedAt = DatabaseContext.ParseIsoDate(r.GetString(5)),
        IsActive = r.GetInt32(6) == 1
    };
}
