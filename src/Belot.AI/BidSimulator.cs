using Belot.Core;

namespace Belot.AI;

/// <summary>
/// Estimates the game points of every possible bid: complete the unseen cards at random
/// many times and play each contract out with the rule-of-thumb players.
/// </summary>
public static class BidSimulator
{
    // the best of several noisy estimates is too optimistic, more so for the big contracts
    private const double SuitMargin = 1.5;
    private const double BigContractMargin = 3.0;
    private const double DoubleMargin = 2.5;

    public static BidAnalysis Evaluate(PlayerView view, int samples, Random rng, CancellationToken token)
    {
        var bidding = view.ReplayBidding();
        var legal = bidding.LegalBids();
        int me = view.Seat, team = view.Team;
        var current = bidding.ToContract();

        var options = new List<(Bid Bid, Contract? Contract)>();
        foreach (var bid in legal)
        {
            Contract? c = bid.Kind switch
            {
                BidKind.Pass => current,
                BidKind.Contract => new Contract(bid.Contract, me),
                BidKind.Double => current! with { Multiplier = 2 },
                BidKind.Redouble => current! with { Multiplier = 4 },
                _ => null
            };
            options.Add((bid, c));
        }

        var sums = new double[options.Count];
        var unseen = CardSet.Indices(~view.Hand).ToArray();
        var bias = Knowledge.From(view).Bias;
        var hands = new uint[4];
        int done = 0;

        for (int s = 0; s < samples && !token.IsCancellationRequested; s++)
        {
            DealRest(view, unseen, bias, rng, hands);

            for (int i = 0; i < options.Count; i++)
                if (options[i].Contract != null)
                    sums[i] += Playout(view.Dealer, hands, options[i].Contract!, team);
            done++;
        }

        var values = options.Select((o, i) => (o.Bid, done == 0 ? 0.0 : sums[i] / done)).ToList();
        return new BidAnalysis(Choose(values), values, done);
    }

    private static Bid Choose(List<(Bid Bid, double Value)> values)
    {
        double pass = values.First(v => v.Bid.Kind == BidKind.Pass).Value;
        Bid best = Bid.Pass;
        double bestValue = pass;

        foreach (var (bid, value) in values)
        {
            double margin = bid.Kind switch
            {
                BidKind.Contract => bid.Contract < ContractType.NoTrumps ? SuitMargin : BigContractMargin,
                BidKind.Double => DoubleMargin,
                BidKind.Redouble => SuitMargin,
                _ => 0
            };
            if (bid.Kind != BidKind.Pass && value - margin > bestValue)
            {
                best = bid;
                bestValue = value - margin;
            }
        }
        return best;
    }

    /// <summary>Gives everybody 8 cards; players who bid get cards that fit their bids more often.</summary>
    private static void DealRest(PlayerView view, int[] unseen, float[][] bias, Random rng, uint[] hands)
    {
        Span<int> need = stackalloc int[4];
        Span<double> weight = stackalloc double[4];
        for (int p = 0; p < 4; p++)
        {
            hands[p] = p == view.Seat ? view.Hand : 0;
            need[p] = 8 - CardSet.Count(hands[p]);
        }

        rng.Shuffle(unseen);
        foreach (int c in unseen)
        {
            double total = 0;
            for (int p = 0; p < 4; p++)
            {
                weight[p] = need[p] * (p == view.Seat ? 1f : bias[p][c]);
                total += weight[p];
            }
            double x = rng.NextDouble() * total;
            int chosen = 0;
            for (int p = 0; p < 4; p++)
            {
                if (weight[p] <= 0) continue;
                chosen = p;
                x -= weight[p];
                if (x < 0) break;
            }
            hands[chosen] |= 1u << c;
            need[chosen]--;
        }
    }

    /// <returns>game points of <paramref name="team"/> minus the other team</returns>
    public static double Playout(int dealer, uint[] hands, Contract contract, int team)
    {
        var deal = Deal.FromHands(dealer, hands, contract);
        var ct = contract.Type;
        while (deal.Phase == DealPhase.Playing)
        {
            int p = deal.CurrentPlayer;
            int card = HeuristicPlay.ChooseCard(deal.Hand(p), deal.LegalCards(), deal.Trick, ct, p, deal.PlayedCards, contract.Team);
            deal.PlayCard(Card.FromIndex(card));
        }
        var score = Scoring.Score(contract, deal.TrickPoints, deal.TricksWon, deal.Declarations, deal.Belots, 0);
        return score.GamePoints[team] - score.GamePoints[1 - team];
    }
}
