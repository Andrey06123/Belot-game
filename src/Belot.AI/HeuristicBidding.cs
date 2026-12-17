using Belot.Core;

namespace Belot.AI;

/// <summary>Counts honours in the 5 visible cards and bids when the count is high enough.</summary>
public static class HeuristicBidding
{
    private const double SuitThreshold = 6.5;
    private const double AllTrumpsThreshold = 6.0;
    private const double NoTrumpsThreshold = 6.0;

    public static double Strength(uint hand, ContractType ct)
    {
        double score = 0;
        for (int s = 0; s < 4; s++)
        {
            uint suit = hand & CardSet.SuitMask(s);
            bool has(Rank r) => (suit & (1u << (s * 8 + (int)r))) != 0;
            int count = CardSet.Count(suit);

            switch (ct)
            {
                case ContractType.AllTrumps:
                    if (has(Rank.Jack)) score += 2.5;
                    if (has(Rank.Nine)) score += has(Rank.Jack) ? 2.0 : 1.2;
                    if (has(Rank.Ace)) score += 0.6;
                    break;

                case ContractType.NoTrumps:
                    if (has(Rank.Ace)) score += 2.2;
                    if (has(Rank.Ten)) score += has(Rank.Ace) ? 1.3 : 0.4;
                    if (has(Rank.King) && has(Rank.Ace) && has(Rank.Ten)) score += 0.6;
                    break;

                default:
                    if (s == (int)ct)
                    {
                        if (has(Rank.Jack)) score += 3.5;
                        if (has(Rank.Nine)) score += 2.5;
                        if (has(Rank.Ace)) score += 1.2;
                        int others = count - (has(Rank.Jack) ? 1 : 0) - (has(Rank.Nine) ? 1 : 0) - (has(Rank.Ace) ? 1 : 0);
                        score += 0.8 * others;
                    }
                    else
                    {
                        if (has(Rank.Ace)) score += 1.0;
                        if (has(Rank.Ten) && has(Rank.Ace)) score += 0.5;
                    }
                    break;
            }
        }
        return score;
    }

    private static double Threshold(ContractType ct) => ct switch
    {
        ContractType.AllTrumps => AllTrumpsThreshold,
        ContractType.NoTrumps => NoTrumpsThreshold,
        _ => SuitThreshold
    };

    public static Bid ChooseBid(PlayerView view)
    {
        var bidding = view.ReplayBidding();
        var legal = bidding.LegalBids();
        uint hand = view.Hand;
        bool partnerHolds = bidding.HighestBidder >= 0 && Seats.SameTeam(view.Seat, bidding.HighestBidder);

        Bid best = Bid.Pass;
        double bestMargin = partnerHolds ? 1.5 : 0;
        foreach (var bid in legal.Where(b => b.Kind == BidKind.Contract))
        {
            double margin = Strength(hand, bid.Contract) - Threshold(bid.Contract);
            if (margin >= bestMargin)
            {
                best = bid;
                bestMargin = margin;
            }
        }
        if (best.Kind == BidKind.Contract) return best;

        if (legal.Contains(Bid.Double) && ShouldDouble(hand, bidding.Highest!.Value)) return Bid.Double;
        return Bid.Pass;
    }

    private static bool ShouldDouble(uint hand, ContractType ct)
    {
        int Count(Rank r) => CardSet.Count(hand & RankMask(r));
        return ct switch
        {
            ContractType.AllTrumps => Count(Rank.Jack) >= 2 && Count(Rank.Nine) >= 1,
            ContractType.NoTrumps => Count(Rank.Ace) >= 3,
            _ => (hand & (1u << ((int)ct * 8 + (int)Rank.Jack))) != 0 &&
                 (hand & (1u << ((int)ct * 8 + (int)Rank.Nine))) != 0
        };
    }

    private static uint RankMask(Rank r) =>
        (1u << (int)r) | (1u << (8 + (int)r)) | (1u << (16 + (int)r)) | (1u << (24 + (int)r));
}
