namespace Belot.AI;

public enum Difficulty { Easy, Medium, Hard }

public static class BotFactory
{
    public static IBot Create(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => new HeuristicBot(),
        Difficulty.Medium => new MonteCarloBot("Medium", MonteCarloSettings.Medium),
        _ => new MonteCarloBot("Hard", MonteCarloSettings.Hard)
    };

    /// <summary>
    /// Same levels with a fixed number of samples and no clock, so arena runs are
    /// repeatable and finish in reasonable time.
    /// </summary>
    public static IBot CreateForArena(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => new HeuristicBot(),
        Difficulty.Medium => new MonteCarloBot("Medium", new MonteCarloSettings(6, 0, 30, 16)),
        _ => new MonteCarloBot("Hard", new MonteCarloSettings(24, 0, 80, 18))
    };
}
