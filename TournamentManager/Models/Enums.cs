namespace TournamentManager.Models;

/// <summary>
/// Статус жизненного цикла турнира.
/// </summary>
public enum TournamentStatus
{
    /// <summary>Регистрация участников (черновик, сетка ещё не сформирована).</summary>
    Registration = 0,

    /// <summary>Турнир запущен, сетка сформирована, идут матчи.</summary>
    InProgress = 1,

    /// <summary>Все матчи сыграны, победители определены.</summary>
    Completed = 2
}

/// <summary>
/// Способ посева участников при генерации олимпийской сетки.
/// </summary>
public enum SeedingMode
{
    /// <summary>По рейтингу (сильнейшие разводятся по разным половинам сетки).</summary>
    ByRating = 0,

    /// <summary>Случайная жеребьёвка.</summary>
    Random = 1,

    /// <summary>По порядку добавления в заявку.</summary>
    RegistrationOrder = 2
}

/// <summary>
/// Статус отдельного матча в турнирной сетке.
/// </summary>
public enum MatchStatus
{
    /// <summary>Ожидает определения одного или обоих участников из предыдущего раунда.</summary>
    Pending = 0,

    /// <summary>Оба участника известны, матч готов к проведению.</summary>
    Ready = 1,

    /// <summary>Матч сыгран, счёт зафиксирован.</summary>
    Completed = 2,

    /// <summary>Технический автопроход (BYE) при неполной сетке.</summary>
    Bye = 3
}

public static class EnumDisplayExtensions
{
    public static string ToDisplayName(this TournamentStatus status) => status switch
    {
        TournamentStatus.Registration => "Регистрация",
        TournamentStatus.InProgress => "Идёт турнир",
        TournamentStatus.Completed => "Завершён",
        _ => status.ToString()
    };

    public static string ToDisplayName(this SeedingMode mode) => mode switch
    {
        SeedingMode.ByRating => "По рейтингу (олимпийский посев)",
        SeedingMode.Random => "Случайная жеребьёвка",
        SeedingMode.RegistrationOrder => "По порядку заявки",
        _ => mode.ToString()
    };

    public static string ToDisplayName(this MatchStatus status) => status switch
    {
        MatchStatus.Pending => "Ожидание соперников",
        MatchStatus.Ready => "Готов к игре",
        MatchStatus.Completed => "Завершён",
        MatchStatus.Bye => "Автопроход (BYE)",
        _ => status.ToString()
    };
}
