using Microsoft.Data.Sqlite;
using TournamentManager.Data;
using TournamentManager.Models;
using TournamentManager.Services;
using TournamentManager.UI;
using TournamentManager.UI.Controls;
using TournamentManager.UI.Dialogs;

namespace TournamentManager.Tests;

public class TournamentManagerTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly DatabaseContext _db;
    private readonly PlayerRepository _playerRepo;
    private readonly TournamentRepository _tournamentRepo;
    private readonly MatchRepository _matchRepo;
    private readonly StatisticsRepository _statsRepo;
    private readonly SingleEliminationService _bracketService;

    public TournamentManagerTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"tm_test_{Guid.NewGuid():N}.db");
        _db = new DatabaseContext(_tempDbPath);
        _db.InitializeDatabase();

        _playerRepo = new PlayerRepository(_db);
        _tournamentRepo = new TournamentRepository(_db);
        _matchRepo = new MatchRepository(_db);
        _statsRepo = new StatisticsRepository(_db);
        _bracketService = new SingleEliminationService(_db, _playerRepo, _tournamentRepo, _matchRepo);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_tempDbPath))
            File.Delete(_tempDbPath);
    }

    [Fact]
    public void OlympicSeedPositions_ForSize8_SeparatesTopSeedsCorrectly()
    {
        int[] positions = SingleEliminationService.BuildOlympicSeedPositions(8);
        Assert.Equal(new[] { 1, 8, 4, 5, 2, 7, 3, 6 }, positions);
    }

    [Fact]
    public void FivePlayers_BracketWithByes_AdvancesTopThreeSeedsAndCompletesCleanly()
    {
        var players = CreatePlayers(5);
        int tid = _tournamentRepo.Add(new Tournament
        {
            Name = "Тест 5 игроков (BYE)",
            Discipline = "Шахматы",
            SeedingMode = SeedingMode.ByRating,
            HasThirdPlaceMatch = true,
            UpdatePlayerRatings = true
        });

        foreach (var p in players)
            _tournamentRepo.AddParticipant(tid, p.Id);

        _bracketService.StartTournamentAndGenerateBracket(tid);

        var matches = _matchRepo.GetByTournament(tid);
        var round1 = matches.Where(m => !m.IsThirdPlaceMatch && m.RoundNumber == 1).ToList();
        Assert.Equal(4, round1.Count);

        // При 5 участниках в сетке на 8 ровно 3 автопрохода (BYE) и 1 реальный матч (#4 vs #5)
        Assert.Equal(3, round1.Count(m => m.Status == MatchStatus.Bye));
        var playableR1 = Assert.Single(round1.Where(m => m.Status == MatchStatus.Ready));

        // Доиграем все матчи до конца
        _bracketService.RecordMatchResult(playableR1.Id, 2, 0, "Четвертьфинал 4 vs 5");

        var round2 = _matchRepo.GetByTournament(tid)
            .Where(m => !m.IsThirdPlaceMatch && m.RoundNumber == 2)
            .ToList();
        Assert.All(round2, sf => Assert.Equal(MatchStatus.Ready, sf.Status));

        foreach (var sf in round2)
            _bracketService.RecordMatchResult(sf.Id, 3, 1);

        var finalsAndBronze = _matchRepo.GetByTournament(tid)
            .Where(m => m.Status == MatchStatus.Ready)
            .ToList();
        Assert.Equal(2, finalsAndBronze.Count); // Финал + матч за 3-е место

        foreach (var fm in finalsAndBronze)
            _bracketService.RecordMatchResult(fm.Id, 3, 2);

        var finished = _tournamentRepo.GetById(tid)!;
        Assert.Equal(TournamentStatus.Completed, finished.Status);
        Assert.NotNull(finished.WinnerPlayerId);
        Assert.NotNull(finished.RunnerUpPlayerId);
        Assert.NotNull(finished.ThirdPlacePlayerId);

        var participants = _tournamentRepo.GetParticipants(tid);
        Assert.Contains(participants, p => p.FinalPlace == 1);
        Assert.Contains(participants, p => p.FinalPlace == 2);
        Assert.Contains(participants, p => p.FinalPlace == 3);
        Assert.Contains(participants, p => p.FinalPlace == 4);
        Assert.Contains(participants, p => p.FinalPlace == 5);
    }

    [Fact]
    public void ThreePlayers_SkipsThirdPlaceMatchAndAssignsThirdPlaceAutomatically()
    {
        var players = CreatePlayers(3);
        int tid = _tournamentRepo.Add(new Tournament
        {
            Name = "Мини-турнир 3 игрока",
            HasThirdPlaceMatch = true
        });

        foreach (var p in players)
            _tournamentRepo.AddParticipant(tid, p.Id);

        _bracketService.StartTournamentAndGenerateBracket(tid);

        var matches = _matchRepo.GetByTournament(tid);
        Assert.DoesNotContain(matches, m => m.IsThirdPlaceMatch);

        // В 1-м раунде (полуфинал) один BYE и один реальный матч
        var sf = Assert.Single(matches.Where(m => m.Status == MatchStatus.Ready));
        _bracketService.RecordMatchResult(sf.Id, 2, 1);

        var final = Assert.Single(_matchRepo.GetByTournament(tid).Where(m => m.Status == MatchStatus.Ready));
        _bracketService.RecordMatchResult(final.Id, 2, 0);

        var finished = _tournamentRepo.GetById(tid)!;
        Assert.Equal(TournamentStatus.Completed, finished.Status);
        Assert.NotNull(finished.ThirdPlacePlayerId);
    }

    [Fact]
    public void ResetMatchAndResetBracket_RestoresExactPlayerRatings()
    {
        var p1 = new Player { FullName = "Альфа Игрок", Rating = 1200 };
        var p2 = new Player { FullName = "Бета Игрок", Rating = 1000 };
        _playerRepo.Add(p1);
        _playerRepo.Add(p2);

        int tid = _tournamentRepo.Add(new Tournament
        {
            Name = "Дуэль 1x1",
            UpdatePlayerRatings = true
        });
        _tournamentRepo.AddParticipant(tid, p1.Id);
        _tournamentRepo.AddParticipant(tid, p2.Id);

        _bracketService.StartTournamentAndGenerateBracket(tid);

        var finalMatch = Assert.Single(_matchRepo.GetByTournament(tid));
        _bracketService.RecordMatchResult(finalMatch.Id, 1, 3, "Апсет");

        Assert.True(_playerRepo.GetById(p1.Id)!.Rating < 1200);
        Assert.True(_playerRepo.GetById(p2.Id)!.Rating > 1000);

        // Сброс результата матча возвращает точный исходный рейтинг и переводит турнир обратно в InProgress
        _bracketService.ResetMatchResult(finalMatch.Id);

        Assert.Equal(1200, _playerRepo.GetById(p1.Id)!.Rating);
        Assert.Equal(1000, _playerRepo.GetById(p2.Id)!.Rating);
        Assert.Equal(TournamentStatus.InProgress, _tournamentRepo.GetById(tid)!.Status);
    }

    [Fact]
    public void DemoSeeder_PopulatesLeaderboardMatchHistoryAndExportsBracketPng()
    {
        var seeder = new DemoDataSeeder(_playerRepo, _tournamentRepo, _matchRepo, _bracketService);
        seeder.SeedSampleData();

        var dash = _statsRepo.GetDashboardSummary();
        Assert.Equal(10, dash.TotalPlayers);
        Assert.Equal(3, dash.TotalTournaments);
        Assert.Equal(1, dash.CompletedTournaments);
        Assert.True(dash.TotalCompletedMatches >= 8);

        var leaderboard = _statsRepo.GetPlayerLeaderboard();
        Assert.Equal(10, leaderboard.Count);
        Assert.Contains(leaderboard, s => s.TournamentsWon == 1);

        var history = _statsRepo.GetMatchHistory();
        Assert.Equal(dash.TotalCompletedMatches, history.Count);

        // Проверим рендеринг визуальной сетки в PNG
        var completedTournament = _tournamentRepo.GetAll(TournamentStatus.Completed).First();
        var matches = _matchRepo.GetByTournament(completedTournament.Id);

        using var canvas = new BracketCanvasControl();
        canvas.SetMatches(matches);

        string pngPath = Path.Combine(Path.GetTempPath(), $"bracket_test_{Guid.NewGuid():N}.png");
        try
        {
            canvas.ExportToPng(pngPath);
            Assert.True(File.Exists(pngPath));
            Assert.True(new FileInfo(pngPath).Length > 1024);
        }
        finally
        {
            if (File.Exists(pngPath))
                File.Delete(pngPath);
        }
    }

    [Fact]
    public void WinFormsMainShellAndDialogs_InstantiateAndBindWithoutErrors()
    {
        var seeder = new DemoDataSeeder(_playerRepo, _tournamentRepo, _matchRepo, _bracketService);
        seeder.SeedSampleData();

        using var mainForm = new MainForm(
            _db,
            _playerRepo,
            _tournamentRepo,
            _matchRepo,
            _statsRepo,
            _bracketService,
            seeder);

        mainForm.CreateControl();
        Assert.Contains("Турнирный менеджер", mainForm.Text);

        var firstPlayer = _playerRepo.GetAll().First();
        using var profileDlg = new PlayerProfileDialog(firstPlayer.Id, _playerRepo, _statsRepo);
        profileDlg.CreateControl();

        using var playerEditDlg = new PlayerEditDialog(firstPlayer);
        playerEditDlg.CreateControl();

        var firstTournament = _tournamentRepo.GetAll().First();
        using var tournamentEditDlg = new TournamentEditDialog(firstTournament);
        tournamentEditDlg.CreateControl();
    }

    private List<Player> CreatePlayers(int count)
    {
        var list = new List<Player>();
        for (int i = 1; i <= count; i++)
        {
            var p = new Player
            {
                FullName = $"Игрок Тестовый {i}",
                Nickname = $"P{i}",
                Rating = 1300 - i * 40
            };
            _playerRepo.Add(p);
            list.Add(p);
        }
        return list;
    }
}
