using TournamentManager.Data;
using TournamentManager.Models;

namespace TournamentManager.Services;

/// <summary>
/// Генератор демонстрационных данных (игроки, завершённый турнир и активный турнир)
/// для быстрой демонстрации всех возможностей приложения.
/// </summary>
public class DemoDataSeeder
{
    private readonly PlayerRepository _playerRepo;
    private readonly TournamentRepository _tournamentRepo;
    private readonly MatchRepository _matchRepo;
    private readonly SingleEliminationService _bracketService;

    public DemoDataSeeder(
        PlayerRepository playerRepo,
        TournamentRepository tournamentRepo,
        MatchRepository matchRepo,
        SingleEliminationService bracketService)
    {
        _playerRepo = playerRepo;
        _tournamentRepo = tournamentRepo;
        _matchRepo = matchRepo;
        _bracketService = bracketService;
    }

    public bool IsDatabaseEmpty() => _playerRepo.GetAll().Count == 0 && _tournamentRepo.GetAll().Count == 0;

    public void SeedSampleData()
    {
        var existingPlayers = _playerRepo.GetAll();
        if (existingPlayers.Count > 0)
            return;

        var samplePlayers = new List<Player>
        {
            new() { FullName = "Соколов Артём Дмитриевич", Nickname = "Falcon", Rating = 1280, Notes = "КМС, победитель весенней серии" },
            new() { FullName = "Морозов Илья Сергеевич", Nickname = "Frost", Rating = 1235, Notes = "Стабильный топ-2 сезона" },
            new() { FullName = "Волков Максим Андреевич", Nickname = "Wolf", Rating = 1190, Notes = "Атакующий стиль игры" },
            new() { FullName = "Лебедев Кирилл Романович", Nickname = "Swan", Rating = 1150, Notes = "Капитан студенческой сборной" },
            new() { FullName = "Новиков Егор Павлович", Nickname = "Nova", Rating = 1120, Notes = "Сильная защита" },
            new() { FullName = "Козлов Даниил Викторович", Nickname = "Lynx", Rating = 1085, Notes = "Дебютант высшей лиги" },
            new() { FullName = "Смирнов Алексей Игоревич", Nickname = "SmirnOff", Rating = 1050, Notes = "Призёр городского кубка" },
            new() { FullName = "Попов Роман Олегович", Nickname = "Vector", Rating = 1020, Notes = "Быстрый темп" },
            new() { FullName = "Васильев Никита Денисович", Nickname = "Titan", Rating = 990, Notes = "Резерв клуба" },
            new() { FullName = "Петров Тимофей Евгеньевич", Nickname = "Spark", Rating = 965, Notes = "Юниорский разряд" }
        };

        foreach (var p in samplePlayers)
        {
            _playerRepo.Add(p);
        }

        // 1. Завершённый турнир на 8 участников
        var completedTournament = new Tournament
        {
            Name = "Весенний Кубок Колледжа 2026",
            Discipline = "Настольный теннис (1x1)",
            Location = "Спортзал №1",
            Description = "Олимпийская система навылет, матчи до 3 побед по партиям.",
            StartDate = DateTime.Today.AddDays(-14),
            SeedingMode = SeedingMode.ByRating,
            HasThirdPlaceMatch = true,
            UpdatePlayerRatings = true
        };
        int t1Id = _tournamentRepo.Add(completedTournament);
        foreach (var p in samplePlayers.Take(8))
            _tournamentRepo.AddParticipant(t1Id, p.Id);

        _bracketService.StartTournamentAndGenerateBracket(t1Id);

        // Проведём все матчи завершённого турнира по раундам
        var t1Scores = new (int S1, int S2, string Note)[]
        {
            (3, 0, "Уверенная победа первого сеяного"),
            (2, 3, "Волевая победа в пятой партии"),
            (3, 1, "Контроль подачи"),
            (3, 2, "Напряжённый четвертьфинал"),
            (3, 1, "Полуфинал №1"),
            (2, 3, "Полуфинал №2 — сенсация"),
            (3, 2, "Финал Кубка"),
            (3, 1, "Бронзовый матч")
        };

        int scoreIdx = 0;
        for (int pass = 0; pass < 4; pass++)
        {
            var readyMatches = _matchRepo.GetByTournament(t1Id)
                .Where(m => m.Status == MatchStatus.Ready)
                .OrderBy(m => m.IsThirdPlaceMatch)
                .ThenBy(m => m.RoundNumber)
                .ThenBy(m => m.MatchOrder)
                .ToList();

            foreach (var m in readyMatches)
            {
                var sc = t1Scores[scoreIdx % t1Scores.Length];
                scoreIdx++;
                _bracketService.RecordMatchResult(m.Id, sc.S1, sc.S2, sc.Note);
            }
        }

        // 2. Активный турнир на 6 участников (демонстрация неполной сетки с BYE!)
        var activeTournament = new Tournament
        {
            Name = "Открытый Блиц-Турнир (Плей-офф)",
            Discipline = "Шахматы (Блиц 3+2)",
            Location = "Аудитория 304",
            Description = "Сетка на 6 игроков с автоматическим выходом топ-2 сеяных в полуфинал (BYE).",
            StartDate = DateTime.Today,
            SeedingMode = SeedingMode.ByRating,
            HasThirdPlaceMatch = true,
            UpdatePlayerRatings = true
        };
        int t2Id = _tournamentRepo.Add(activeTournament);
        foreach (var p in samplePlayers.Skip(1).Take(6))
            _tournamentRepo.AddParticipant(t2Id, p.Id);

        _bracketService.StartTournamentAndGenerateBracket(t2Id);

        // Сыграем один матч 1/4 финала, чтобы турнир был наглядно в процессе
        var firstReady = _matchRepo.GetByTournament(t2Id).FirstOrDefault(m => m.Status == MatchStatus.Ready);
        if (firstReady != null)
        {
            _bracketService.RecordMatchResult(firstReady.Id, 2, 1, "Тай-брейк в армагеддоне");
        }

        // 3. Новый турнир на этапе регистрации участников
        var draftTournament = new Tournament
        {
            Name = "Итоговый Чемпионат Семестра",
            Discipline = "Киберспорт 1v1",
            Location = "Компьютерный класс Б-12",
            Description = "Регистрация открыта. Сетка будет сформирована перед началом игр.",
            StartDate = DateTime.Today.AddDays(7),
            SeedingMode = SeedingMode.ByRating,
            HasThirdPlaceMatch = true,
            UpdatePlayerRatings = true
        };
        int t3Id = _tournamentRepo.Add(draftTournament);
        foreach (var p in samplePlayers.Take(5))
            _tournamentRepo.AddParticipant(t3Id, p.Id);
    }
}
