namespace Belot.Core;

public enum DeclarationKind { Sequence, FourOfAKind, Belot }

public sealed record Declaration(int Player, DeclarationKind Kind, uint Cards, int Points, int Length, int TopRank, int Suit)
{
    public int Team => Player & 1;

    public string Name => Kind switch
    {
        DeclarationKind.Belot => "Belot",
        DeclarationKind.FourOfAKind => "Four " + PluralRank(TopRank),
        _ => Length switch { 3 => "Tierce", 4 => "Quarte", _ => "Quint" }
    };

    private static string PluralRank(int rank) => (Rank)rank switch
    {
        Rank.Nine => "nines",
        Rank.Ten => "tens",
        Rank.Jack => "jacks",
        Rank.Queen => "queens",
        Rank.King => "kings",
        _ => "aces"
    };

    public override string ToString() => $"{Seats.Name(Player)}: {Name} ({Points})  {CardSet.ToString(Cards)}";
}

public static class Declarations
{
    private static readonly int[] CarreRanks =
        { (int)Rank.Nine, (int)Rank.Ten, (int)Rank.Jack, (int)Rank.Queen, (int)Rank.King, (int)Rank.Ace };

    public static int CarrePoints(int rank) => (Rank)rank switch
    {
        Rank.Jack => 200,
        Rank.Nine => 150,
        _ => 100
    };

    public static int SequencePoints(int length) => length switch { 3 => 20, 4 => 50, _ => 100 };

    /// <summary>
    /// Sequences and four-of-a-kinds in an 8 card hand (none in No trumps).
    /// A card is used only once; when a card could go either way the
    /// combination with the most points is taken.
    /// </summary>
    public static List<Declaration> Find(uint hand, int player, ContractType ct)
    {
        var result = new List<Declaration>();
        if (ct == ContractType.NoTrumps) return result;

        var carres = new List<int>();
        foreach (int r in CarreRanks)
        {
            uint m = RankMask(r);
            if ((hand & m) == m) carres.Add(r);
        }

        int bestPoints = -1;
        for (int subset = 0; subset < 1 << carres.Count; subset++)
        {
            var list = new List<Declaration>();
            uint rest = hand;
            for (int i = 0; i < carres.Count; i++)
            {
                if ((subset & (1 << i)) == 0) continue;
                uint m = RankMask(carres[i]);
                rest &= ~m;
                list.Add(new Declaration(player, DeclarationKind.FourOfAKind, m, CarrePoints(carres[i]), 4, carres[i], -1));
            }
            AddSequences(rest, player, list);

            int points = list.Sum(d => d.Points);
            if (points > bestPoints)
            {
                bestPoints = points;
                result = list;
            }
        }
        return result;
    }

    private static uint RankMask(int rank) =>
        (1u << rank) | (1u << (8 + rank)) | (1u << (16 + rank)) | (1u << (24 + rank));

    private static void AddSequences(uint cards, int player, List<Declaration> list)
    {
        for (int suit = 0; suit < 4; suit++)
        {
            int bits = (int)((cards >> (suit * 8)) & 0xFF);
            int r = 0;
            while (r < 8)
            {
                if ((bits & (1 << r)) == 0) { r++; continue; }
                int start = r;
                while (r < 8 && (bits & (1 << r)) != 0) r++;
                int length = r - start;
                if (length < 3) continue;

                if (length == 8)
                {
                    // eight in a row: quint from the top + tierce below it
                    list.Add(Sequence(player, suit, 3, 5));
                    list.Add(Sequence(player, suit, 0, 3));
                }
                else
                {
                    list.Add(Sequence(player, suit, start, length));
                }
            }
        }
    }

    private static Declaration Sequence(int player, int suit, int start, int length)
    {
        uint mask = 0;
        for (int i = start; i < start + length; i++) mask |= 1u << (suit * 8 + i);
        return new Declaration(player, DeclarationKind.Sequence, mask, SequencePoints(length), length, start + length - 1, suit);
    }

    /// <summary>
    /// Team whose sequences count: the one with the best sequence (longer, then higher
    /// top card, then trump suit). -1 when nobody has one or it's a tie.
    /// </summary>
    public static int SequenceWinner(IEnumerable<Declaration> declarations, ContractType ct)
    {
        Declaration?[] best = new Declaration?[2];
        foreach (var d in declarations.Where(d => d.Kind == DeclarationKind.Sequence))
        {
            var current = best[d.Team];
            if (current == null || Compare(d, current, ct) > 0) best[d.Team] = d;
        }

        if (best[0] == null && best[1] == null) return -1;
        if (best[0] == null) return 1;
        if (best[1] == null) return 0;
        int cmp = Compare(best[0]!, best[1]!, ct);
        return cmp > 0 ? 0 : cmp < 0 ? 1 : -1;
    }

    private static int Compare(Declaration a, Declaration b, ContractType ct)
    {
        if (a.Length != b.Length) return a.Length.CompareTo(b.Length);
        if (a.TopRank != b.TopRank) return a.TopRank.CompareTo(b.TopRank);
        bool ta = ct < ContractType.NoTrumps && a.Suit == (int)ct;
        bool tb = ct < ContractType.NoTrumps && b.Suit == (int)ct;
        return ta == tb ? 0 : ta ? 1 : -1;
    }

    /// <summary>Declaration points per team (four-of-a-kinds always, sequences only for the winner).</summary>
    public static int[] Score(IEnumerable<Declaration> declarations, ContractType ct)
    {
        var points = new int[2];
        if (ct == ContractType.NoTrumps) return points;
        var list = declarations.ToList();
        int winner = SequenceWinner(list, ct);
        foreach (var d in list)
        {
            if (d.Kind == DeclarationKind.Sequence && d.Team != winner) continue;
            points[d.Team] += d.Points;
        }
        return points;
    }
}
