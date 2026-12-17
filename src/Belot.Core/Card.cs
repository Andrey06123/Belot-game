using System.Numerics;

namespace Belot.Core;

public enum Suit { Clubs, Diamonds, Hearts, Spades }

/// <summary>Natural order, used for sequences.</summary>
public enum Rank { Seven, Eight, Nine, Ten, Jack, Queen, King, Ace }

/// <summary>Card index = suit * 8 + rank, so a hand fits into a uint bit mask.</summary>
public readonly record struct Card(Suit Suit, Rank Rank)
{
    private static readonly string[] RankNames = { "7", "8", "9", "10", "J", "Q", "K", "A" };
    private static readonly char[] SuitSymbols = { '♣', '♦', '♥', '♠' };

    public int Index => (int)Suit * 8 + (int)Rank;
    public uint Mask => 1u << Index;
    public bool IsRed => Suit is Suit.Diamonds or Suit.Hearts;
    public string RankName => RankNames[(int)Rank];
    public char SuitSymbol => SuitSymbols[(int)Suit];

    public static Card FromIndex(int index) => new((Suit)(index >> 3), (Rank)(index & 7));

    /// <summary>Parses "JS", "10H", "AC", "7D".</summary>
    public static Card Parse(string text)
    {
        text = text.Trim().ToUpperInvariant();
        var suit = text[^1] switch
        {
            'C' => Suit.Clubs,
            'D' => Suit.Diamonds,
            'H' => Suit.Hearts,
            'S' => Suit.Spades,
            _ => throw new FormatException($"Bad suit in '{text}'")
        };
        int rank = Array.IndexOf(RankNames, text[..^1]);
        if (rank < 0) throw new FormatException($"Bad rank in '{text}'");
        return new Card(suit, (Rank)rank);
    }

    public override string ToString() => RankName + SuitSymbol;
}

public static class CardSet
{
    public static uint SuitMask(int suit) => 0xFFu << (suit * 8);

    public static int Count(uint mask) => BitOperations.PopCount(mask);

    public static IEnumerable<Card> Cards(uint mask)
    {
        while (mask != 0)
        {
            int i = BitOperations.TrailingZeroCount(mask);
            mask &= mask - 1;
            yield return Card.FromIndex(i);
        }
    }

    public static IEnumerable<int> Indices(uint mask)
    {
        while (mask != 0)
        {
            int i = BitOperations.TrailingZeroCount(mask);
            mask &= mask - 1;
            yield return i;
        }
    }

    /// <summary>"JS 9S AH" -> mask</summary>
    public static uint Parse(string cards)
    {
        uint mask = 0;
        foreach (var part in cards.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            mask |= Card.Parse(part).Mask;
        return mask;
    }

    public static string ToString(uint mask) => string.Join(" ", Cards(mask));
}
