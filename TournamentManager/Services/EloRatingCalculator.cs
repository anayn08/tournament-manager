namespace TournamentManager.Services;

/// <summary>
/// Калькулятор изменения индивидуального рейтинга участников по системе Эло (Elo).
/// </summary>
public static class EloRatingCalculator
{
    private const int DefaultKFactor = 32;

    /// <summary>
    /// Вычисляет изменение рейтинга (Delta1, Delta2) по итогам матча без ничьих.
    /// </summary>
    public static (int Delta1, int Delta2) CalculateDeltas(int rating1, int rating2, bool player1Won, int kFactor = DefaultKFactor)
    {
        double expected1 = 1.0 / (1.0 + Math.Pow(10.0, (rating2 - rating1) / 400.0));
        double actual1 = player1Won ? 1.0 : 0.0;

        int delta1 = (int)Math.Round(kFactor * (actual1 - expected1), MidpointRounding.AwayFromZero);
        if (player1Won && delta1 < 1)
            delta1 = 1;
        if (!player1Won && delta1 > -1)
            delta1 = -1;

        return (delta1, -delta1);
    }
}
