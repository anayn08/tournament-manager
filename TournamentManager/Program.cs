using TournamentManager.Data;
using TournamentManager.Services;
using TournamentManager.UI;

namespace TournamentManager;

internal static class Program
{
    /// <summary>
    /// Главная точка входа в приложение «Турнирный менеджер».
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var dbContext = new DatabaseContext();
        dbContext.InitializeDatabase();

        var playerRepo = new PlayerRepository(dbContext);
        var tournamentRepo = new TournamentRepository(dbContext);
        var matchRepo = new MatchRepository(dbContext);
        var statsRepo = new StatisticsRepository(dbContext);
        var bracketService = new SingleEliminationService(dbContext, playerRepo, tournamentRepo, matchRepo);
        var demoSeeder = new DemoDataSeeder(playerRepo, tournamentRepo, matchRepo, bracketService);

        // При самом первом запуске приложения заполняем БД наглядными демо-данными один раз
        string firstRunMarker = Path.Combine(Path.GetDirectoryName(dbContext.DbFilePath)!, ".initial_seed_done");
        if (!File.Exists(firstRunMarker) && demoSeeder.IsDatabaseEmpty())
        {
            demoSeeder.SeedSampleData();
            File.WriteAllText(firstRunMarker, DateTime.Now.ToString("O"));
        }

        Application.Run(new MainForm(
            dbContext,
            playerRepo,
            tournamentRepo,
            matchRepo,
            statsRepo,
            bracketService,
            demoSeeder));
    }
}
