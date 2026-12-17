using Belot.Core;

namespace Belot.AI;

/// <summary>Deals the unseen cards to the other players so that every known fact holds.</summary>
public static class DealSampler
{
    private const int Attempts = 40;

    public static bool TrySample(Knowledge k, Random rng, uint[] hands)
    {
        uint knownAll = 0;
        for (int p = 0; p < 4; p++) knownAll |= k.Known[p];
        uint pool = ~(k.Hand | k.Played | knownAll);
        var cards = CardSet.Indices(pool).ToArray();
        var need = new int[4];

        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            if (Deal(k, rng, hands, cards, need, useExclusions: true)) return true;
        }
        // should not happen with correct inference; better a rough sample than none
        return Deal(k, rng, hands, cards, need, useExclusions: false);
    }

    private static bool Deal(Knowledge k, Random rng, uint[] hands, int[] cards, int[] need, bool useExclusions)
    {
        for (int p = 0; p < 4; p++)
        {
            hands[p] = k.Known[p];
            need[p] = p == k.Seat ? 0 : k.Sizes[p] - CardSet.Count(k.Known[p]);
            if (need[p] < 0) return false;
        }
        hands[k.Seat] = k.Hand;

        // most constrained cards first, random order otherwise
        rng.Shuffle(cards);
        if (useExclusions)
        {
            var keys = cards.Select(c => Holders(k, c)).ToArray();
            Array.Sort(keys, cards);
        }

        Span<double> weight = stackalloc double[4];
        foreach (int c in cards)
        {
            double total = 0;
            for (int p = 0; p < 4; p++)
            {
                weight[p] = 0;
                if (p == k.Seat || need[p] == 0) continue;
                if (useExclusions && (k.Excluded[p] & (1u << c)) != 0) continue;
                weight[p] = need[p] * k.Bias[p][c];
                total += weight[p];
            }
            if (total <= 0) return false;

            double x = rng.NextDouble() * total;
            int chosen = -1;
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
        return true;
    }

    private static int Holders(Knowledge k, int card)
    {
        int n = 0;
        for (int p = 0; p < 4; p++)
            if (p != k.Seat && (k.Excluded[p] & (1u << card)) == 0) n++;
        return n;
    }
}
