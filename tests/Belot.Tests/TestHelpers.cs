using Belot.Core;

namespace Belot.Tests;

internal static class T
{
    public static uint Cards(string s) => CardSet.Parse(s);
    public static int C(string s) => Card.Parse(s).Index;

    /// <summary>Builds a trick from the cards already played, starting with <paramref name="leader"/>.</summary>
    public static TrickState Trick(int leader, ContractType ct, string played = "")
    {
        var t = TrickState.Start(leader);
        foreach (var part in played.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            t = t.Play(C(part), ct);
        return t;
    }

    public static string Legal(string hand, TrickState trick, ContractType ct) =>
        Sorted(Rules.LegalMask(Cards(hand), trick, ct));

    public static string Sorted(uint mask) => CardSet.ToString(mask);
    public static string Sorted(string cards) => CardSet.ToString(Cards(cards));
}
