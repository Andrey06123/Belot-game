using Belot.Core;

namespace Belot.AI;

/// <summary>
/// What one player can deduce from public information: cards that must be in a hand
/// (declarations, belot) and cards that can't be (voids, trump limits from forced plays,
/// a K/Q played without belot). Bids only give a soft bias for the sampler.
/// </summary>
public sealed class Knowledge
{
    private Knowledge(int seat) => Seat = seat;

    public int Seat { get; }
    public uint Hand { get; private set; }
    public uint Played { get; private set; }
    public uint[] Known { get; } = new uint[4];
    public uint[] Excluded { get; } = new uint[4];
    public int[] Sizes { get; private set; } = new int[4];

    /// <summary>Sampling weight of a card going to a player (1 = no information).</summary>
    public float[][] Bias { get; } = Enumerable.Range(0, 4).Select(_ => Enumerable.Repeat(1f, 32).ToArray()).ToArray();

    public static Knowledge From(PlayerView view)
    {
        var k = new Knowledge(view.Seat)
        {
            Hand = view.Hand,
            Played = view.PlayedCards,
            Sizes = view.HandSizes.ToArray()
        };

        for (int p = 0; p < 4; p++)
            if (p != k.Seat) k.Excluded[p] = k.Hand | k.Played;

        k.ApplyBids(view);
        if (view.Contract != null) k.ApplyPlays(view);

        foreach (var d in view.Declarations)
            if (d.Player != k.Seat) k.Known[d.Player] |= d.Cards;

        for (int p = 0; p < 4; p++)
        {
            k.Known[p] &= ~k.Played;
            if (p == k.Seat) k.Known[p] = k.Hand;
        }
        for (int p = 0; p < 4; p++)
        {
            if (p == k.Seat) continue;
            for (int q = 0; q < 4; q++)
                if (q != p) k.Excluded[q] |= k.Known[p];
            k.Excluded[p] &= ~k.Known[p];
        }
        return k;
    }

    private void ApplyBids(PlayerView view)
    {
        foreach (var r in view.Bids)
        {
            if (r.Player == Seat) continue;
            var bias = Bias[r.Player];
            if (r.Bid.Kind == BidKind.Contract)
            {
                switch (r.Bid.Contract)
                {
                    case ContractType.AllTrumps:
                        Boost(bias, Rank.Jack, 2.5f);
                        Boost(bias, Rank.Nine, 1.8f);
                        break;
                    case ContractType.NoTrumps:
                        Boost(bias, Rank.Ace, 2.5f);
                        Boost(bias, Rank.Ten, 1.5f);
                        break;
                    default:
                        int s = (int)r.Bid.Contract;
                        for (int rank = 0; rank < 8; rank++) bias[s * 8 + rank] *= 1.6f;
                        bias[s * 8 + (int)Rank.Jack] *= 2f;
                        bias[s * 8 + (int)Rank.Nine] *= 1.6f;
                        break;
                }
            }
        }
    }

    private static void Boost(float[] bias, Rank rank, float factor)
    {
        for (int s = 0; s < 4; s++) bias[s * 8 + (int)rank] *= factor;
    }

    private void ApplyPlays(PlayerView view)
    {
        var ct = view.Contract!.Type;
        uint trumpMask = ct < ContractType.NoTrumps ? CardSet.SuitMask((int)ct) : 0;
        var t = TrickState.Start(Seats.Next(view.Dealer));

        foreach (var play in view.Plays)
        {
            int p = play.Player, c = play.Card.Index;
            if (p != Seat)
            {
                if (t.Count > 0) InferFromFollow(p, c, t, ct, trumpMask);
                InferBelot(p, c, play.Belot, t, ct);
            }

            t = t.Play(c, ct);
            if (t.IsComplete) t = TrickState.Start(t.WinningPlayer);
        }
    }

    private void InferFromFollow(int p, int c, in TrickState t, ContractType ct, uint trumpMask)
    {
        int led = t.LedSuit;
        int win = t.WinningCard;

        if (c >> 3 != led)
        {
            Excluded[p] |= CardSet.SuitMask(led);    // void in the led suit

            if (trumpMask != 0 && !Seats.SameTeam(p, t.WinningPlayer))
            {
                bool playedTrump = (trumpMask & (1u << c)) != 0;
                if ((trumpMask & (1u << win)) != 0)
                {
                    // had to overtrump; didn't -> nothing higher than the winning trump
                    if (!playedTrump || !Rules.Beats(c, win, ct))
                        Excluded[p] |= Rules.HigherInSuit(win, ct);
                }
                else if (!playedTrump)
                {
                    Excluded[p] |= trumpMask;         // had to trump and didn't
                }
            }
            return;
        }

        // followed suit in a trump suit without going over: nothing higher in that suit
        if (Rules.IsTrump(led, ct) && win >> 3 == led && !Rules.Beats(c, win, ct))
            Excluded[p] |= Rules.HigherInSuit(win, ct);
    }

    private void InferBelot(int p, int c, bool belot, in TrickState t, ContractType ct)
    {
        int rank = c & 7, suit = c >> 3;
        if (ct == ContractType.NoTrumps || (rank != (int)Rank.Queen && rank != (int)Rank.King)) return;

        bool counts = ct == ContractType.AllTrumps
            ? t.Count == 0 || t.LedSuit == suit
            : suit == (int)ct;
        if (!counts) return;

        int other = suit * 8 + (rank == (int)Rank.Queen ? (int)Rank.King : (int)Rank.Queen);
        // no belot announced -> the player did not hold the other card
        if (belot) Known[p] |= 1u << other;
        else Excluded[p] |= 1u << other;
    }
}
