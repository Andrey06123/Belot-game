using Belot.Core;

namespace Belot.AI;

/// <summary>Easy level: rules of thumb for both bidding and play.</summary>
public sealed class HeuristicBot : IBot
{
    public string Name => "Easy";

    public void Reset(int seed) { }

    public Bid ChooseBid(PlayerView view, CancellationToken token) => HeuristicBidding.ChooseBid(view);

    public Card ChooseCard(PlayerView view, CancellationToken token)
    {
        var contract = view.Contract!;
        int card = HeuristicPlay.ChooseCard(view.Hand, view.LegalCards, view.Trick, contract.Type,
            view.Seat, view.PlayedCards, contract.Team);
        return Card.FromIndex(card);
    }
}
