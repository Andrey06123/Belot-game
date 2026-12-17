using Belot.Core;

namespace Belot.AI;

/// <summary>
/// Rules of thumb for card play. Uses only the own hand and the cards already played.
/// Also used for the fast playouts in bidding simulations.
/// </summary>
public static class HeuristicPlay
{
    public static int ChooseCard(uint hand, uint legal, in TrickState trick, ContractType ct,
        int seat, uint played, int bidderTeam)
    {
        if (CardSet.Count(legal) == 1) return CardSet.Indices(legal).First();

        uint unseen = ~(played | hand);
        return trick.Count == 0
            ? Lead(hand, legal, ct, seat, unseen, bidderTeam)
            : Follow(legal, trick, ct, seat, unseen);
    }

    private static bool IsMaster(int card, uint unseen, ContractType ct) =>
        (Rules.HigherInSuit(card, ct) & unseen) == 0;

    private static uint TrumpMask(ContractType ct) =>
        ct < ContractType.NoTrumps ? CardSet.SuitMask((int)ct) : 0;

    private static int Lead(uint hand, uint legal, ContractType ct, int seat, uint unseen, int bidderTeam)
    {
        uint trumps = hand & TrumpMask(ct);

        // the declarer's side pulls trumps with its top trump
        if (trumps != 0 && Seats.Team(seat) == bidderTeam && (unseen & TrumpMask(ct)) != 0)
        {
            foreach (int c in ByPower(trumps, ct, descending: true))
                if (IsMaster(c, unseen, ct)) return c;
        }

        // cash a master card in a side suit, the most valuable first
        int bestMaster = -1;
        foreach (int c in CardSet.Indices(legal & ~TrumpMask(ct)))
        {
            if (!IsMaster(c, unseen, ct)) continue;
            if (bestMaster < 0 || Rules.Points(c, ct) > Rules.Points(bestMaster, ct)) bestMaster = c;
        }
        if (bestMaster >= 0) return bestMaster;

        // otherwise a low card from the longest side suit
        uint side = legal & ~TrumpMask(ct);
        if (side == 0) side = legal;
        int bestSuit = -1, bestLen = -1;
        for (int s = 0; s < 4; s++)
        {
            int len = CardSet.Count(side & CardSet.SuitMask(s));
            if (len > bestLen) { bestLen = len; bestSuit = s; }
        }
        return Cheapest(side & CardSet.SuitMask(bestSuit), ct);
    }

    private static int Follow(uint legal, in TrickState trick, ContractType ct, int seat, uint unseen)
    {
        bool last = trick.Count == 3;
        uint winners = 0;
        foreach (int c in CardSet.Indices(legal))
            if (Rules.Beats(c, trick.WinningCard, ct)) winners |= 1u << c;

        if (Seats.SameTeam(seat, trick.WinningPlayer))
        {
            // partner has it: give points if it is safe, otherwise something cheap
            bool safe = last || IsMaster(trick.WinningCard, unseen, ct);
            return safe ? MostPoints(legal, ct) : Cheapest(legal, ct);
        }

        if (winners != 0)
        {
            if (last) return ByPower(winners, ct, descending: false).First();

            int top = ByPower(winners, ct, descending: true).First();
            if (IsMaster(top, unseen, ct) && (top >> 3) == trick.LedSuit) return top;
            if (trick.Points >= 10 || (winners & TrumpMask(ct)) != 0)
                return ByPower(winners, ct, descending: false).First();
        }
        return Cheapest(legal, ct);
    }

    private static IEnumerable<int> ByPower(uint mask, ContractType ct, bool descending)
    {
        var cards = CardSet.Indices(mask);
        return descending
            ? cards.OrderByDescending(c => Rules.Power(c, ct))
            : cards.OrderBy(c => Rules.Power(c, ct));
    }

    /// <summary>Lowest points, keeping trumps for later.</summary>
    private static int Cheapest(uint mask, ContractType ct)
    {
        uint trumps = TrumpMask(ct);
        return CardSet.Indices(mask)
            .OrderBy(c => (trumps & (1u << c)) != 0 ? 1 : 0)
            .ThenBy(c => Rules.Points(c, ct))
            .ThenBy(c => Rules.Power(c, ct))
            .First();
    }

    /// <summary>Most points, preferring not to give away trumps.</summary>
    private static int MostPoints(uint mask, ContractType ct)
    {
        uint trumps = TrumpMask(ct);
        return CardSet.Indices(mask)
            .OrderBy(c => (trumps & (1u << c)) != 0 ? 1 : 0)
            .ThenByDescending(c => Rules.Points(c, ct))
            .ThenBy(c => Rules.Power(c, ct))
            .First();
    }
}
