namespace Belot.AI;

public enum Difficulty { Easy, Medium, Hard }

public static class BotFactory
{
    public static IBot Create(Difficulty difficulty) => difficulty switch
    {
        _ => new HeuristicBot()
    };
}
