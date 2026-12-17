namespace Belot.Core;

public static class Rules
{
    // indexed by Rank (7 8 9 10 J Q K A)
    private static readonly int[] TrumpOrder = { 0, 1, 6, 4, 7, 2, 3, 5 };
    private static readonly int[] PlainOrder = { 0, 1, 2, 6, 3, 4, 5, 7 };
    private static readonly int[] TrumpPoints = { 0, 0, 14, 10, 20, 3, 4, 11 };
    private static readonly int[] PlainPoints = { 0, 0, 0, 10, 2, 3, 4, 11 };

    private static readonly uint[] HigherTrump = new uint[32];
    private static readonly uint[] HigherPlain = new uint[32];

    static Rules()
    {
        for (int c = 0; c < 32; c++)
        {
            int suit = c >> 3, rank = c & 7;
            for (int r = 0; r < 8; r++)
            {
                if (TrumpOrder[r] > TrumpOrder[rank]) HigherTrump[c] |= 1u << (suit * 8 + r);
                if (PlainOrder[r] > PlainOrder[rank]) HigherPlain[c] |= 1u << (suit * 8 + r);
            }
        }
    }

    public static bool IsTrump(int suit, ContractType ct) =>
        ct == ContractType.AllTrumps || (int)ct == suit;

    public static bool IsTrumpCard(int card, ContractType ct) => IsTrump(card >> 3, ct);

    public static int Points(int card, ContractType ct) =>
        IsTrumpCard(card, ct) ? TrumpPoints[card & 7] : PlainPoints[card & 7];

    public static int Points(Card card, ContractType ct) => Points(card.Index, ct);

    /// <summary>Strength inside its own suit, 0..7.</summary>
    public static int Power(int card, ContractType ct) =>
        IsTrumpCard(card, ct) ? TrumpOrder[card & 7] : PlainOrder[card & 7];

    /// <summary>Cards of the same suit that beat <paramref name="card"/>.</summary>
    public static uint HigherInSuit(int card, ContractType ct) =>
        IsTrumpCard(card, ct) ? HigherTrump[card] : HigherPlain[card];

    /// <summary>Does <paramref name="card"/> beat the card currently winning the trick?</summary>
    public static bool Beats(int card, int winning, ContractType ct)
    {
        if (card >> 3 == winning >> 3)
            return Power(card, ct) > Power(winning, ct);
        // different suit: only a trump beats a non-trump (winning card is led suit or trump)
        return ct < ContractType.NoTrumps && card >> 3 == (int)ct;
    }

    /// <summary>Points in the deal before No-trumps doubling: card points + 10 for the last trick.</summary>
    public static int TotalPoints(ContractType ct) => ct switch
    {
        ContractType.AllTrumps => 258,
        ContractType.NoTrumps => 130,
        _ => 162
    };

    /// <summary>
    /// Legal cards for the player whose turn it is in <paramref name="trick"/>.
    /// Follow suit; in trumps (and every suit in All trumps) go higher if possible.
    /// In a suit contract, when void and an opponent is winning: trump, or overtrump
    /// if the trick is already trumped. If you can't overtrump or the partner is winning,
    /// anything goes. No trumps: just follow suit.
    /// </summary>
    public static uint LegalMask(uint hand, in TrickState trick, ContractType ct)
    {
        if (trick.Count == 0) return hand;

        int led = trick.LedSuit;
        uint follow = hand & CardSet.SuitMask(led);
        if (follow != 0)
        {
            if (IsTrump(led, ct) && trick.WinningCard >> 3 == led)
            {
                uint higher = follow & HigherInSuit(trick.WinningCard, ct);
                if (higher != 0) return higher;
            }
            return follow;
        }

        if (ct >= ContractType.NoTrumps) return hand;

        int player = trick.NextPlayer;
        if (Seats.SameTeam(player, trick.WinningPlayer)) return hand;

        uint trumps = hand & CardSet.SuitMask((int)ct);
        if (trumps == 0) return hand;

        if (trick.WinningCard >> 3 == (int)ct)
        {
            uint higher = trumps & HigherInSuit(trick.WinningCard, ct);
            return higher != 0 ? higher : hand;
        }
        return trumps;
    }

    /// <summary>
    /// Belot: playing the first of K+Q of trumps. In All trumps any suit counts,
    /// but only if that suit is led (or the player leads it).
    /// </summary>
    public static bool IsBelot(uint handBeforePlay, int card, in TrickState trickBefore, ContractType ct)
    {
        if (ct == ContractType.NoTrumps) return false;
        int rank = card & 7, suit = card >> 3;
        if (rank != (int)Rank.Queen && rank != (int)Rank.King) return false;

        int other = suit * 8 + (rank == (int)Rank.Queen ? (int)Rank.King : (int)Rank.Queen);
        if ((handBeforePlay & (1u << other)) == 0) return false;

        if (ct != ContractType.AllTrumps) return suit == (int)ct;
        int led = trickBefore.Count == 0 ? suit : trickBefore.LedSuit;
        return led == suit;
    }
}
