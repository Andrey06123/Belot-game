using Belot.Core;

namespace Belot.AI;

/// <summary>Plays a random legal card and mostly passes. Only useful as a baseline.</summary>
public sealed class RandomBot : IBot
{
    private Random _rng = new(0);

    public string Name => "Random";

    public void Reset(int seed) => _rng = new Random(seed);

    public Bid ChooseBid(PlayerView view, CancellationToken token)
    {
        var bids = view.LegalBids();
        if (_rng.NextDouble() < 0.75) return Bid.Pass;
        var options = bids.Where(b => b.Kind != BidKind.Redouble).ToList();
        return options[_rng.Next(options.Count)];
    }

    public Card ChooseCard(PlayerView view, CancellationToken token)
    {
        var legal = CardSet.Cards(view.LegalCards).ToList();
        return legal[_rng.Next(legal.Count)];
    }
}
