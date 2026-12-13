using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TournamentManager.Data;

/// <summary>
/// Контекст локальной базы данных SQLite.
/// Отвечает за инициализацию схемы, выдачу подключений и резервное копирование.
/// </summary>
public class DatabaseContext
{
    public string DbFilePath { get; }
    private readonly string _connectionString;

    public DatabaseContext(string? customDbFilePath = null)
    {
        if (string.IsNullOrWhiteSpace(customDbFilePath))
        {
            string dataDir = Path.Combine(AppContext.BaseDirectory, "Data");
            Directory.CreateDirectory(dataDir);
            DbFilePath = Path.Combine(dataDir, "tournament_manager.db");
        }
        else
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(customDbFilePath));
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
            DbFilePath = Path.GetFullPath(customDbFilePath);
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = DbFilePath,
            ForeignKeys = true,
            Mode = SqliteOpenMode.ReadWriteCreate
        };
        _connectionString = builder.ToString();
    }

    /// <summary>
    /// Открывает новое соединение с включённым контролем внешних ключей.
    /// </summary>
    public SqliteConnection CreateOpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();

        return connection;
    }

    /// <summary>
    /// Создаёт таблицы и индексы БД, если они ещё не существуют.
    /// </summary>
    public void InitializeDatabase()
    {
        using var connection = CreateOpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Players (
                Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName    TEXT    NOT NULL,
                Nickname    TEXT    NOT NULL DEFAULT '',
                Rating      INTEGER NOT NULL DEFAULT 1000,
                Notes       TEXT    NOT NULL DEFAULT '',
                CreatedAt   TEXT    NOT NULL,
                IsActive    INTEGER NOT NULL DEFAULT 1
            );

            CREATE TABLE IF NOT EXISTS Tournaments (
                Id                  INTEGER PRIMARY KEY AUTOINCREMENT,
                Name                TEXT    NOT NULL,
                Discipline          TEXT    NOT NULL DEFAULT '',
                Description         TEXT    NOT NULL DEFAULT '',
                Location            TEXT    NOT NULL DEFAULT '',
                StartDate           TEXT    NOT NULL,
                EndDate             TEXT    NULL,
                Status              INTEGER NOT NULL DEFAULT 0,
                SeedingMode         INTEGER NOT NULL DEFAULT 0,
                HasThirdPlaceMatch  INTEGER NOT NULL DEFAULT 1,
                UpdatePlayerRatings INTEGER NOT NULL DEFAULT 1,
                WinnerPlayerId      INTEGER NULL REFERENCES Players(Id) ON DELETE SET NULL,
                RunnerUpPlayerId    INTEGER NULL REFERENCES Players(Id) ON DELETE SET NULL,
                ThirdPlacePlayerId  INTEGER NULL REFERENCES Players(Id) ON DELETE SET NULL,
                CreatedAt           TEXT    NOT NULL
            );

            CREATE TABLE IF NOT EXISTS TournamentParticipants (
                Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                TournamentId  INTEGER NOT NULL REFERENCES Tournaments(Id) ON DELETE CASCADE,
                PlayerId      INTEGER NOT NULL REFERENCES Players(Id) ON DELETE RESTRICT,
                SeedNumber    INTEGER NOT NULL DEFAULT 0,
                RatingAtStart INTEGER NOT NULL DEFAULT 1000,
                FinalPlace    INTEGER NULL,
                UNIQUE(TournamentId, PlayerId)
            );

            CREATE TABLE IF NOT EXISTS Matches (
                Id                  INTEGER PRIMARY KEY AUTOINCREMENT,
                TournamentId        INTEGER NOT NULL REFERENCES Tournaments(Id) ON DELETE CASCADE,
                RoundNumber         INTEGER NOT NULL,
                MatchOrder          INTEGER NOT NULL,
                IsThirdPlaceMatch   INTEGER NOT NULL DEFAULT 0,
                Player1Id           INTEGER NULL REFERENCES Players(Id) ON DELETE RESTRICT,
                Player2Id           INTEGER NULL REFERENCES Players(Id) ON DELETE RESTRICT,
                Score1              INTEGER NULL,
                Score2              INTEGER NULL,
                WinnerId            INTEGER NULL REFERENCES Players(Id) ON DELETE RESTRICT,
                Status              INTEGER NOT NULL DEFAULT 0,
                NextMatchId         INTEGER NULL REFERENCES Matches(Id) ON DELETE SET NULL,
                NextMatchSlot       INTEGER NULL,
                LoserNextMatchId    INTEGER NULL REFERENCES Matches(Id) ON DELETE SET NULL,
                LoserNextMatchSlot  INTEGER NULL,
                RatingDelta1        INTEGER NOT NULL DEFAULT 0,
                RatingDelta2        INTEGER NOT NULL DEFAULT 0,
                ScheduledAt         TEXT    NULL,
                PlayedAt            TEXT    NULL,
                Notes               TEXT    NOT NULL DEFAULT ''
            );

            CREATE INDEX IF NOT EXISTS IX_Players_Rating ON Players(Rating DESC);
            CREATE INDEX IF NOT EXISTS IX_Participants_Tournament ON TournamentParticipants(TournamentId);
            CREATE INDEX IF NOT EXISTS IX_Participants_Player ON TournamentParticipants(PlayerId);
            CREATE INDEX IF NOT EXISTS IX_Matches_Tournament ON Matches(TournamentId, RoundNumber, MatchOrder);
            CREATE INDEX IF NOT EXISTS IX_Matches_Players ON Matches(Player1Id, Player2Id);
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Создаёт горячую резервную копию файла БД SQLite.
    /// </summary>
    public void BackupTo(string destinationPath)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        if (File.Exists(destinationPath))
            File.Delete(destinationPath);

        using var source = CreateOpenConnection();
        var destBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = destinationPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        };
        using var destination = new SqliteConnection(destBuilder.ToString());
        destination.Open();
        source.BackupDatabase(destination);
    }

    public static string ToIsoString(DateTime dt) =>
        dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static DateTime ParseIsoDate(string value)
    {
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt;
        return DateTime.Now;
    }

    public static DateTime? ParseNullableIsoDate(object? dbValue)
    {
        if (dbValue is null or DBNull)
            return null;
        string? str = dbValue.ToString();
        if (string.IsNullOrWhiteSpace(str))
            return null;
        return ParseIsoDate(str);
    }
}
