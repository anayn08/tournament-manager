using Microsoft.Data.Sqlite;
using TournamentManager.Data;
using TournamentManager.Models;

namespace TournamentManager.Services;

/// <summary>
/// Сервис формирования и ведения турнирной сетки по олимпийской системе (Single Elimination).
/// Поддерживает любое число участников от 2 до 64, олимпийский посев, BYE-автопроходы,
/// матч за 3-е место, обновление рейтинга Эло и безопасное редактирование/сброс результатов.
/// </summary>
public class SingleEliminationService
{
    public const int MinParticipants = 2;
    public const int MaxParticipants = 64;

    private readonly DatabaseContext _db;
    private readonly PlayerRepository _playerRepo;
    private readonly TournamentRepository _tournamentRepo;
    private readonly MatchRepository _matchRepo;

    public SingleEliminationService(
        DatabaseContext db,
        PlayerRepository playerRepo,
        TournamentRepository tournamentRepo,
        MatchRepository matchRepo)
    {
        _db = db;
        _playerRepo = playerRepo;
        _tournamentRepo = tournamentRepo;
        _matchRepo = matchRepo;
    }

    /// <summary>
    /// Генерирует стандартный олимпийский порядок посевных номеров для сетки размера 2^k.
    /// Например, для 8: [1, 8, 4, 5, 2, 7, 3, 6] — пары (1-8), (4-5), (2-7), (3-6).
    /// Это гарантирует, что фавориты #1 и #2 встретятся не раньше финала,
    /// а при неполной сетке два BYE никогда не попадут в одну пару.
    /// </summary>
    public static int[] BuildOlympicSeedPositions(int bracketSize)
    {
        if (bracketSize < 2 || (bracketSize & (bracketSize - 1)) != 0)
            throw new ArgumentException("Размер сетки должен быть степенью двойки >= 2.", nameof(bracketSize));

        var seeds = new List<int> { 1, 2 };
        while (seeds.Count < bracketSize)
        {
            int nextSum = seeds.Count * 2 + 1;
            var expanded = new List<int>(seeds.Count * 2);
            foreach (int s in seeds)
            {
                expanded.Add(s);
                expanded.Add(nextSum - s);
            }
            seeds = expanded;
        }
        return seeds.ToArray();
    }

    public static int NextPowerOfTwo(int n)
    {
        int power = 2;
        while (power < n)
            power <<= 1;
        return power;
    }

    /// <summary>
    /// Запускает турнир: присваивает посевные номера, формирует все раунды олимпийской сетки
    /// и автоматически продвигает участников с техническим проходом (BYE) во 2-й раунд.
    /// </summary>
    public void StartTournamentAndGenerateBracket(int tournamentId, int? randomSeed = null)
    {
        var tournament = _tournamentRepo.GetById(tournamentId)
            ?? throw new InvalidOperationException("Турнир не найден.");

        if (tournament.Status != TournamentStatus.Registration)
            throw new InvalidOperationException("Турнирная сетка уже сформирована.");

        var participants = _tournamentRepo.GetParticipants(tournamentId);
        if (participants.Count < MinParticipants)
            throw new InvalidOperationException($"Для формирования олимпийской сетки нужно минимум {MinParticipants} участника (сейчас: {participants.Count}).");

        if (participants.Count > MaxParticipants)
            throw new InvalidOperationException($"Максимальное количество участников — {MaxParticipants}.");

        // Сортировка участников согласно выбранному методу посева
        List<TournamentParticipant> ordered = OrderParticipantsForSeeding(participants, tournament.SeedingMode, randomSeed);

        int count = ordered.Count;
        int bracketSize = NextPowerOfTwo(count);
        int totalRounds = (int)Math.Log2(bracketSize);
        bool createThirdPlace = tournament.HasThirdPlaceMatch && count >= 4;

        using var conn = _db.CreateOpenConnection();
        using var tx = conn.BeginTransaction();

        // 1. Фиксируем посевные номера (1..N) и актуальный стартовый рейтинг
        for (int i = 0; i < ordered.Count; i++)
        {
            ordered[i].SeedNumber = i + 1;
            ordered[i].RatingAtStart = ordered[i].CurrentPlayerRating;

            using var updSeed = conn.CreateCommand();
            updSeed.Transaction = tx;
            updSeed.CommandText = """
                UPDATE TournamentParticipants
                SET SeedNumber = @seed,
                    RatingAtStart = @rating,
                    FinalPlace = NULL
                WHERE Id = @id;
                """;
            updSeed.Parameters.AddWithValue("@seed", ordered[i].SeedNumber);
            updSeed.Parameters.AddWithValue("@rating", ordered[i].RatingAtStart);
            updSeed.Parameters.AddWithValue("@id", ordered[i].Id);
            updSeed.ExecuteNonQuery();
        }

        // 2. Создаём пустые матчи от Финала к 1-му раунду (или от 1-го к Финалу и связываем NextMatchId)
        var matchIdsByRound = new Dictionary<(int Round, int Order), int>();
        for (int round = 1; round <= totalRounds; round++)
        {
            int matchesInRound = bracketSize >> round;
            for (int order = 1; order <= matchesInRound; order++)
            {
                int matchId = InsertEmptyMatch(conn, tx, tournamentId, round, order, isThirdPlace: false);
                matchIdsByRound[(round, order)] = matchId;
            }
        }

        int? thirdPlaceMatchId = null;
        if (createThirdPlace)
        {
            thirdPlaceMatchId = InsertEmptyMatch(conn, tx, tournamentId, totalRounds, 2, isThirdPlace: true);
        }

        // 3. Связываем переходы между раундами (NextMatchId / NextMatchSlot и матч за 3-е место)
        for (int round = 1; round < totalRounds; round++)
        {
            int matchesInRound = bracketSize >> round;
            bool isSemifinal = round == totalRounds - 1;

            for (int order = 1; order <= matchesInRound; order++)
            {
                int currentId = matchIdsByRound[(round, order)];
                int nextOrder = (order + 1) / 2;
                int nextSlot = (order % 2 == 1) ? 1 : 2;
                int nextId = matchIdsByRound[(round + 1, nextOrder)];

                int? loserNextId = (isSemifinal && thirdPlaceMatchId.HasValue) ? thirdPlaceMatchId.Value : null;
                int? loserNextSlot = (isSemifinal && thirdPlaceMatchId.HasValue) ? order : null;

                using var linkCmd = conn.CreateCommand();
                linkCmd.Transaction = tx;
                linkCmd.CommandText = """
                    UPDATE Matches
                    SET NextMatchId = @nextId,
                        NextMatchSlot = @nextSlot,
                        LoserNextMatchId = @loserId,
                        LoserNextMatchSlot = @loserSlot
                    WHERE Id = @id;
                    """;
                linkCmd.Parameters.AddWithValue("@nextId", nextId);
                linkCmd.Parameters.AddWithValue("@nextSlot", nextSlot);
                linkCmd.Parameters.AddWithValue("@loserId", loserNextId.HasValue ? loserNextId.Value : DBNull.Value);
                linkCmd.Parameters.AddWithValue("@loserSlot", loserNextSlot.HasValue ? loserNextSlot.Value : DBNull.Value);
                linkCmd.Parameters.AddWithValue("@id", currentId);
                linkCmd.ExecuteNonQuery();
            }
        }

        // 4. Заполняем 1-й раунд по олимпийской расстановке и обрабатываем BYE
        int[] seedPositions = BuildOlympicSeedPositions(bracketSize);
        int round1Matches = bracketSize / 2;

        for (int order = 1; order <= round1Matches; order++)
        {
            int seed1 = seedPositions[(order - 1) * 2];
            int seed2 = seedPositions[(order - 1) * 2 + 1];

            int? p1Id = seed1 <= count ? ordered[seed1 - 1].PlayerId : null;
            int? p2Id = seed2 <= count ? ordered[seed2 - 1].PlayerId : null;
            int matchId = matchIdsByRound[(1, order)];

            if (p1Id.HasValue && p2Id.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    UPDATE Matches
                    SET Player1Id = @p1,
                        Player2Id = @p2,
                        Status = @status
                    WHERE Id = @id;
                    """;
                cmd.Parameters.AddWithValue("@p1", p1Id.Value);
                cmd.Parameters.AddWithValue("@p2", p2Id.Value);
                cmd.Parameters.AddWithValue("@status", (int)MatchStatus.Ready);
                cmd.Parameters.AddWithValue("@id", matchId);
                cmd.ExecuteNonQuery();
            }
            else
            {
                // Один из слотов пуст -> технический автопроход (BYE)
                int advancingPlayerId = p1Id ?? p2Id
                    ?? throw new InvalidOperationException("Оба слота матча 1-го раунда оказались пустыми.");

                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    UPDATE Matches
                    SET Player1Id = @p1,
                        Player2Id = @p2,
                        WinnerId = @winner,
                        Status = @status
                    WHERE Id = @id;
                    """;
                cmd.Parameters.AddWithValue("@p1", p1Id.HasValue ? p1Id.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@p2", p2Id.HasValue ? p2Id.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@winner", advancingPlayerId);
                cmd.Parameters.AddWithValue("@status", (int)MatchStatus.Bye);
                cmd.Parameters.AddWithValue("@id", matchId);
                cmd.ExecuteNonQuery();

                if (totalRounds > 1)
                {
                    int nextOrder = (order + 1) / 2;
                    int nextSlot = (order % 2 == 1) ? 1 : 2;
                    int nextMatchId = matchIdsByRound[(2, nextOrder)];
                    PlacePlayerIntoMatchSlot(conn, tx, nextMatchId, nextSlot, advancingPlayerId);
                }
            }
        }

        // 5. Переводим турнир в статус InProgress
        using (var updT = conn.CreateCommand())
        {
            updT.Transaction = tx;
            updT.CommandText = """
                UPDATE Tournaments
                SET Status = @status,
                    EndDate = NULL,
                    WinnerPlayerId = NULL,
                    RunnerUpPlayerId = NULL,
                    ThirdPlacePlayerId = NULL
                WHERE Id = @id;
                """;
            updT.Parameters.AddWithValue("@status", (int)TournamentStatus.InProgress);
            updT.Parameters.AddWithValue("@id", tournamentId);
            updT.ExecuteNonQuery();
        }

        tx.Commit();
    }

    /// <summary>
    /// Регистрирует или обновляет счёт матча, начисляет рейтинг Эло и продвигает победителя по сетке.
    /// </summary>
    public void RecordMatchResult(int matchId, int score1, int score2, string? notes = null)
    {
        if (score1 < 0 || score2 < 0)
            throw new ArgumentException("Счёт не может быть отрицательным.");

        if (score1 == score2)
            throw new ArgumentException("В олимпийской системе (навылет) матч не может завершиться вничью.");

        using var conn = _db.CreateOpenConnection();
        using var tx = conn.BeginTransaction();

        var match = _matchRepo.GetById(conn, tx, matchId)
            ?? throw new InvalidOperationException("Матч не найден.");

        if (match.Status == MatchStatus.Bye)
            throw new InvalidOperationException("Матч с автопроходом (BYE) не требует ввода счёта.");

        if (match.Player1Id == null || match.Player2Id == null)
            throw new InvalidOperationException("Оба участника матча должны быть определены перед вводом счёта.");

        var tournament = GetTournamentInTx(conn, tx, match.TournamentId);

        int newWinnerId = score1 > score2 ? match.Player1Id.Value : match.Player2Id.Value;
        int newLoserId = score1 > score2 ? match.Player2Id.Value : match.Player1Id.Value;

        // Если матч уже был завершён — проверяем возможность корректировки
        if (match.Status == MatchStatus.Completed)
        {
            bool winnerChanged = match.WinnerId != newWinnerId;
            if (winnerChanged)
            {
                EnsureDownstreamMatchesNotPlayed(conn, tx, match);
            }

            // Откатываем прошлое изменение рейтинга
            if (match.RatingDelta1 != 0)
                _playerRepo.AdjustRating(conn, tx, match.Player1Id.Value, -match.RatingDelta1);
            if (match.RatingDelta2 != 0)
                _playerRepo.AdjustRating(conn, tx, match.Player2Id.Value, -match.RatingDelta2);
        }

        // Рассчитываем новое изменение рейтинга Эло (если включено в настройках турнира)
        int delta1 = 0;
        int delta2 = 0;
        if (tournament.UpdatePlayerRatings)
        {
            int r1 = GetPlayerRatingInTx(conn, tx, match.Player1Id.Value);
            int r2 = GetPlayerRatingInTx(conn, tx, match.Player2Id.Value);
            (delta1, delta2) = EloRatingCalculator.CalculateDeltas(r1, r2, score1 > score2);

            _playerRepo.AdjustRating(conn, tx, match.Player1Id.Value, delta1);
            _playerRepo.AdjustRating(conn, tx, match.Player2Id.Value, delta2);
        }

        // Сохраняем результат матча
        using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = """
                UPDATE Matches
                SET Score1 = @s1,
                    Score2 = @s2,
                    WinnerId = @winner,
                    Status = @status,
                    RatingDelta1 = @d1,
                    RatingDelta2 = @d2,
                    PlayedAt = @playedAt,
                    Notes = @notes
                WHERE Id = @id;
                """;
            upd.Parameters.AddWithValue("@s1", score1);
            upd.Parameters.AddWithValue("@s2", score2);
            upd.Parameters.AddWithValue("@winner", newWinnerId);
            upd.Parameters.AddWithValue("@status", (int)MatchStatus.Completed);
            upd.Parameters.AddWithValue("@d1", delta1);
            upd.Parameters.AddWithValue("@d2", delta2);
            upd.Parameters.AddWithValue("@playedAt", DatabaseContext.ToIsoString(DateTime.Now));
            upd.Parameters.AddWithValue("@notes", (notes ?? match.Notes).Trim());
            upd.Parameters.AddWithValue("@id", matchId);
            upd.ExecuteNonQuery();
        }

        // Продвигаем победителя в следующий раунд
        if (match.NextMatchId.HasValue && match.NextMatchSlot.HasValue)
        {
            PlacePlayerIntoMatchSlot(conn, tx, match.NextMatchId.Value, match.NextMatchSlot.Value, newWinnerId);
        }

        // Продвигаем проигравшего полуфинала в матч за 3-е место
        if (match.LoserNextMatchId.HasValue && match.LoserNextMatchSlot.HasValue)
        {
            PlacePlayerIntoMatchSlot(conn, tx, match.LoserNextMatchId.Value, match.LoserNextMatchSlot.Value, newLoserId);
        }

        // Пересчитываем статус завершения турнира и итоговые места участников
        RecalculateTournamentCompletion(conn, tx, match.TournamentId);

        tx.Commit();
    }

    /// <summary>
    /// Сбрасывает введённый результат конкретного матча (если зависимые матчи следующего раунда ещё не сыграны).
    /// </summary>
    public void ResetMatchResult(int matchId)
    {
        using var conn = _db.CreateOpenConnection();
        using var tx = conn.BeginTransaction();

        var match = _matchRepo.GetById(conn, tx, matchId)
            ?? throw new InvalidOperationException("Матч не найден.");

        if (match.Status != MatchStatus.Completed)
            throw new InvalidOperationException("Сбросить результат можно только у завершённого матча.");

        EnsureDownstreamMatchesNotPlayed(conn, tx, match);

        if (match.Player1Id.HasValue && match.RatingDelta1 != 0)
            _playerRepo.AdjustRating(conn, tx, match.Player1Id.Value, -match.RatingDelta1);
        if (match.Player2Id.HasValue && match.RatingDelta2 != 0)
            _playerRepo.AdjustRating(conn, tx, match.Player2Id.Value, -match.RatingDelta2);

        using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = """
                UPDATE Matches
                SET Score1 = NULL,
                    Score2 = NULL,
                    WinnerId = NULL,
                    Status = @status,
                    RatingDelta1 = 0,
                    RatingDelta2 = 0,
                    PlayedAt = NULL
                WHERE Id = @id;
                """;
            upd.Parameters.AddWithValue("@status", (int)MatchStatus.Ready);
            upd.Parameters.AddWithValue("@id", matchId);
            upd.ExecuteNonQuery();
        }

        if (match.NextMatchId.HasValue && match.NextMatchSlot.HasValue)
        {
            ClearPlayerFromMatchSlot(conn, tx, match.NextMatchId.Value, match.NextMatchSlot.Value);
        }

        if (match.LoserNextMatchId.HasValue && match.LoserNextMatchSlot.HasValue)
        {
            ClearPlayerFromMatchSlot(conn, tx, match.LoserNextMatchId.Value, match.LoserNextMatchSlot.Value);
        }

        RecalculateTournamentCompletion(conn, tx, match.TournamentId);

        tx.Commit();
    }

    /// <summary>
    /// Полностью сбрасывает турнирную сетку и возвращает турнир на этап регистрации участников,
    /// откатывая все рейтинговые начисления этого турнира.
    /// </summary>
    public void ResetBracketToRegistration(int tournamentId)
    {
        using var conn = _db.CreateOpenConnection();
        using var tx = conn.BeginTransaction();

        var matches = _matchRepo.GetByTournament(conn, tx, tournamentId);
        foreach (var m in matches.Where(m => m.Status == MatchStatus.Completed))
        {
            if (m.Player1Id.HasValue && m.RatingDelta1 != 0)
                _playerRepo.AdjustRating(conn, tx, m.Player1Id.Value, -m.RatingDelta1);
            if (m.Player2Id.HasValue && m.RatingDelta2 != 0)
                _playerRepo.AdjustRating(conn, tx, m.Player2Id.Value, -m.RatingDelta2);
        }

        using (var delMatches = conn.CreateCommand())
        {
            delMatches.Transaction = tx;
            delMatches.CommandText = "DELETE FROM Matches WHERE TournamentId = @tid;";
            delMatches.Parameters.AddWithValue("@tid", tournamentId);
            delMatches.ExecuteNonQuery();
        }

        using (var resetParticipants = conn.CreateCommand())
        {
            resetParticipants.Transaction = tx;
            resetParticipants.CommandText = """
                UPDATE TournamentParticipants
                SET SeedNumber = 0,
                    FinalPlace = NULL
                WHERE TournamentId = @tid;
                """;
            resetParticipants.Parameters.AddWithValue("@tid", tournamentId);
            resetParticipants.ExecuteNonQuery();
        }

        using (var resetTournament = conn.CreateCommand())
        {
            resetTournament.Transaction = tx;
            resetTournament.CommandText = """
                UPDATE Tournaments
                SET Status = @status,
                    EndDate = NULL,
                    WinnerPlayerId = NULL,
                    RunnerUpPlayerId = NULL,
                    ThirdPlacePlayerId = NULL
                WHERE Id = @tid;
                """;
            resetTournament.Parameters.AddWithValue("@status", (int)TournamentStatus.Registration);
            resetTournament.Parameters.AddWithValue("@tid", tournamentId);
            resetTournament.ExecuteNonQuery();
        }

        tx.Commit();
    }

    private static List<TournamentParticipant> OrderParticipantsForSeeding(
        List<TournamentParticipant> participants,
        SeedingMode mode,
        int? randomSeed)
    {
        return mode switch
        {
            SeedingMode.ByRating => participants
                .OrderByDescending(p => p.CurrentPlayerRating)
                .ThenBy(p => p.PlayerFullName, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),

            SeedingMode.Random => Shuffle(participants, randomSeed),

            SeedingMode.RegistrationOrder => participants
                .OrderBy(p => p.Id)
                .ToList(),

            _ => participants.ToList()
        };
    }

    private static List<TournamentParticipant> Shuffle(List<TournamentParticipant> source, int? seed)
    {
        var rng = seed.HasValue ? new Random(seed.Value) : Random.Shared;
        var copy = source.ToList();
        for (int i = copy.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }
        return copy;
    }

    private static int InsertEmptyMatch(
        SqliteConnection conn,
        SqliteTransaction tx,
        int tournamentId,
        int roundNumber,
        int matchOrder,
        bool isThirdPlace)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO Matches (TournamentId, RoundNumber, MatchOrder, IsThirdPlaceMatch, Status)
            VALUES (@tid, @round, @order, @third, @status);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("@tid", tournamentId);
        cmd.Parameters.AddWithValue("@round", roundNumber);
        cmd.Parameters.AddWithValue("@order", matchOrder);
        cmd.Parameters.AddWithValue("@third", isThirdPlace ? 1 : 0);
        cmd.Parameters.AddWithValue("@status", (int)MatchStatus.Pending);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void PlacePlayerIntoMatchSlot(
        SqliteConnection conn,
        SqliteTransaction tx,
        int targetMatchId,
        int slot,
        int playerId)
    {
        string column = slot == 1 ? "Player1Id" : "Player2Id";
        using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = $"UPDATE Matches SET {column} = @pid WHERE Id = @id;";
            upd.Parameters.AddWithValue("@pid", playerId);
            upd.Parameters.AddWithValue("@id", targetMatchId);
            upd.ExecuteNonQuery();
        }

        UpdateMatchReadyOrPendingStatus(conn, tx, targetMatchId);
    }

    private static void ClearPlayerFromMatchSlot(
        SqliteConnection conn,
        SqliteTransaction tx,
        int targetMatchId,
        int slot)
    {
        string column = slot == 1 ? "Player1Id" : "Player2Id";
        using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = $"UPDATE Matches SET {column} = NULL WHERE Id = @id;";
            upd.Parameters.AddWithValue("@id", targetMatchId);
            upd.ExecuteNonQuery();
        }

        UpdateMatchReadyOrPendingStatus(conn, tx, targetMatchId);
    }

    private static void UpdateMatchReadyOrPendingStatus(SqliteConnection conn, SqliteTransaction tx, int matchId)
    {
        using var check = conn.CreateCommand();
        check.Transaction = tx;
        check.CommandText = "SELECT Player1Id, Player2Id, Status FROM Matches WHERE Id = @id;";
        check.Parameters.AddWithValue("@id", matchId);

        using var r = check.ExecuteReader();
        if (!r.Read())
            return;

        bool hasP1 = !r.IsDBNull(0);
        bool hasP2 = !r.IsDBNull(1);
        var currentStatus = (MatchStatus)r.GetInt32(2);
        r.Close();

        if (currentStatus is MatchStatus.Completed or MatchStatus.Bye)
            return;

        var newStatus = (hasP1 && hasP2) ? MatchStatus.Ready : MatchStatus.Pending;
        using var upd = conn.CreateCommand();
        upd.Transaction = tx;
        upd.CommandText = "UPDATE Matches SET Status = @st WHERE Id = @id;";
        upd.Parameters.AddWithValue("@st", (int)newStatus);
        upd.Parameters.AddWithValue("@id", matchId);
        upd.ExecuteNonQuery();
    }

    private void EnsureDownstreamMatchesNotPlayed(SqliteConnection conn, SqliteTransaction tx, Match match)
    {
        if (match.NextMatchId.HasValue)
        {
            var next = _matchRepo.GetById(conn, tx, match.NextMatchId.Value);
            if (next is { Status: MatchStatus.Completed })
            {
                throw new InvalidOperationException(
                    "Нельзя изменить победителя или сбросить счёт этого матча, так как следующий матч по сетке уже сыгран. " +
                    "Сначала сбросьте результат следующего матча.");
            }
        }

        if (match.LoserNextMatchId.HasValue)
        {
            var loserNext = _matchRepo.GetById(conn, tx, match.LoserNextMatchId.Value);
            if (loserNext is { Status: MatchStatus.Completed })
            {
                throw new InvalidOperationException(
                    "Нельзя изменить победителя или сбросить счёт полуфинала, так как матч за 3-е место уже сыгран. " +
                    "Сначала сбросьте результат матча за 3-е место.");
            }
        }
    }

    private void RecalculateTournamentCompletion(SqliteConnection conn, SqliteTransaction tx, int tournamentId)
    {
        var matches = _matchRepo.GetByTournament(conn, tx, tournamentId);
        if (matches.Count == 0)
            return;

        // Сперва сбрасываем итоговые места
        using (var clearPlaces = conn.CreateCommand())
        {
            clearPlaces.Transaction = tx;
            clearPlaces.CommandText = "UPDATE TournamentParticipants SET FinalPlace = NULL WHERE TournamentId = @tid;";
            clearPlaces.Parameters.AddWithValue("@tid", tournamentId);
            clearPlaces.ExecuteNonQuery();
        }

        int totalRounds = matches.Where(m => !m.IsThirdPlaceMatch).Max(m => m.RoundNumber);
        var finalMatch = matches.First(m => !m.IsThirdPlaceMatch && m.RoundNumber == totalRounds);
        var thirdPlaceMatch = matches.FirstOrDefault(m => m.IsThirdPlaceMatch);

        // Проставляем места всем уже выбывшим участникам
        foreach (var m in matches.Where(m => !m.IsThirdPlaceMatch && m.Status == MatchStatus.Completed))
        {
            int? loserId = GetLoserId(m);
            if (!loserId.HasValue)
                continue;

            if (m.RoundNumber == totalRounds)
            {
                SetParticipantPlace(conn, tx, tournamentId, loserId.Value, 2);
                if (m.WinnerId.HasValue)
                    SetParticipantPlace(conn, tx, tournamentId, m.WinnerId.Value, 1);
            }
            else if (m.RoundNumber == totalRounds - 1)
            {
                if (thirdPlaceMatch == null)
                {
                    SetParticipantPlace(conn, tx, tournamentId, loserId.Value, 3);
                }
            }
            else
            {
                int place = (1 << (totalRounds - m.RoundNumber)) + 1;
                SetParticipantPlace(conn, tx, tournamentId, loserId.Value, place);
            }
        }

        if (thirdPlaceMatch is { Status: MatchStatus.Completed })
        {
            if (thirdPlaceMatch.WinnerId.HasValue)
                SetParticipantPlace(conn, tx, tournamentId, thirdPlaceMatch.WinnerId.Value, 3);
            int? fourthId = GetLoserId(thirdPlaceMatch);
            if (fourthId.HasValue)
                SetParticipantPlace(conn, tx, tournamentId, fourthId.Value, 4);
        }

        bool allFinished = matches.All(m => m.Status is MatchStatus.Completed or MatchStatus.Bye);
        if (allFinished)
        {
            int? winnerId = finalMatch.WinnerId;
            int? runnerUpId = GetLoserId(finalMatch);
            int? thirdId = null;

            if (thirdPlaceMatch != null)
            {
                thirdId = thirdPlaceMatch.WinnerId;
            }
            else if (totalRounds >= 2)
            {
                // Если матча за 3-е место не было (например, при 3 участниках или отключённой опции)
                var sfLosers = matches
                    .Where(m => !m.IsThirdPlaceMatch && m.RoundNumber == totalRounds - 1 && m.Status == MatchStatus.Completed)
                    .Select(GetLoserId)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .ToList();

                if (sfLosers.Count >= 1)
                    thirdId = sfLosers[0];
            }

            using var updT = conn.CreateCommand();
            updT.Transaction = tx;
            updT.CommandText = """
                UPDATE Tournaments
                SET Status = @status,
                    EndDate = @endDate,
                    WinnerPlayerId = @w,
                    RunnerUpPlayerId = @r,
                    ThirdPlacePlayerId = @t
                WHERE Id = @tid;
                """;
            updT.Parameters.AddWithValue("@status", (int)TournamentStatus.Completed);
            updT.Parameters.AddWithValue("@endDate", DatabaseContext.ToIsoString(DateTime.Now));
            updT.Parameters.AddWithValue("@w", winnerId.HasValue ? winnerId.Value : DBNull.Value);
            updT.Parameters.AddWithValue("@r", runnerUpId.HasValue ? runnerUpId.Value : DBNull.Value);
            updT.Parameters.AddWithValue("@t", thirdId.HasValue ? thirdId.Value : DBNull.Value);
            updT.Parameters.AddWithValue("@tid", tournamentId);
            updT.ExecuteNonQuery();
        }
        else
        {
            using var updT = conn.CreateCommand();
            updT.Transaction = tx;
            updT.CommandText = """
                UPDATE Tournaments
                SET Status = @status,
                    EndDate = NULL,
                    WinnerPlayerId = NULL,
                    RunnerUpPlayerId = NULL,
                    ThirdPlacePlayerId = NULL
                WHERE Id = @tid;
                """;
            updT.Parameters.AddWithValue("@status", (int)TournamentStatus.InProgress);
            updT.Parameters.AddWithValue("@tid", tournamentId);
            updT.ExecuteNonQuery();
        }
    }

    private static int? GetLoserId(Match m)
    {
        if (!m.WinnerId.HasValue || !m.Player1Id.HasValue || !m.Player2Id.HasValue)
            return null;
        return m.WinnerId == m.Player1Id ? m.Player2Id : m.Player1Id;
    }

    private static void SetParticipantPlace(
        SqliteConnection conn,
        SqliteTransaction tx,
        int tournamentId,
        int playerId,
        int place)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE TournamentParticipants
            SET FinalPlace = @place
            WHERE TournamentId = @tid AND PlayerId = @pid;
            """;
        cmd.Parameters.AddWithValue("@place", place);
        cmd.Parameters.AddWithValue("@tid", tournamentId);
        cmd.Parameters.AddWithValue("@pid", playerId);
        cmd.ExecuteNonQuery();
    }

    private static Tournament GetTournamentInTx(SqliteConnection conn, SqliteTransaction tx, int id)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id, Status, HasThirdPlaceMatch, UpdatePlayerRatings FROM Tournaments WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);

        using var r = cmd.ExecuteReader();
        if (!r.Read())
            throw new InvalidOperationException("Турнир не найден.");

        return new Tournament
        {
            Id = r.GetInt32(0),
            Status = (TournamentStatus)r.GetInt32(1),
            HasThirdPlaceMatch = r.GetInt32(2) == 1,
            UpdatePlayerRatings = r.GetInt32(3) == 1
        };
    }

    private static int GetPlayerRatingInTx(SqliteConnection conn, SqliteTransaction tx, int playerId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Rating FROM Players WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", playerId);
        object? res = cmd.ExecuteScalar();
        return res is null or DBNull ? 1000 : Convert.ToInt32(res);
    }
}
