using Belot.Core;

namespace Belot.AI;

/// <summary>A computer player. It only ever sees a <see cref="PlayerView"/>.</summary>
public interface IBot
{
    string Name { get; }

    /// <summary>Called before each deal so a replayed deal plays out the same way.</summary>
    void Reset(int seed);

    Bid ChooseBid(PlayerView view, CancellationToken token);

    Card ChooseCard(PlayerView view, CancellationToken token);
}
