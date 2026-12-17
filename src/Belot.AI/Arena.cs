using Belot.Core;

namespace Belot.AI;

public sealed record ArenaResult(int Games, int WinsA, int WinsB, long PointsA, long PointsB)
{
    public double WinRateA => Games == 0 ? 0 : (double)WinsA / Games;
}

/// <summary>
/// Bot against bot. Games come in pairs with the same seed and the teams swapped,
/// so both sides get the same cards.
/// </summary>
public static class Arena
{
    public static ArenaResult Run(int games, Func<IBot> teamA, Func<IBot> teamB, int seed,
        IProgress<ArenaResult>? progress = null, CancellationToken token = default, int parallelism = -1)
    {
        int played = 0, winsA = 0, winsB = 0;
        long pointsA = 0, pointsB = 0;
        var options = new ParallelOptions
        {
            CancellationToken = token,
            MaxDegreeOfParallelism = parallelism > 0 ? parallelism : Environment.ProcessorCount
        };

        try
        {
            Parallel.For(0, games, options, i =>
            {
                bool aIsEven = i % 2 == 0;           // team A sits South/North in even games
                var bots = new IBot[4];
                for (int s = 0; s < 4; s++)
                    bots[s] = (s % 2 == 0) == aIsEven ? teamA() : teamB();

                int gameSeed = unchecked(seed * 7919 + i / 2);
                var game = GameRunner.PlayGame(gameSeed, bots, (i / 2) & 3, token);

                int teamOfA = aIsEven ? 0 : 1;
                Interlocked.Add(ref pointsA, game.Scores[teamOfA]);
                Interlocked.Add(ref pointsB, game.Scores[1 - teamOfA]);
                if (game.Winner == teamOfA) Interlocked.Increment(ref winsA);
                else if (game.Winner >= 0) Interlocked.Increment(ref winsB);
                int n = Interlocked.Increment(ref played);
                progress?.Report(new ArenaResult(n, winsA, winsB, Interlocked.Read(ref pointsA), Interlocked.Read(ref pointsB)));
            });
        }
        catch (OperationCanceledException)
        {
        }

        return new ArenaResult(played, winsA, winsB, pointsA, pointsB);
    }
}
