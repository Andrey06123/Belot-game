namespace Belot.Core;

/// <summary>Small immutable trick state, cheap enough for the search.</summary>
public readonly record struct TrickState(
    int Leader, int Count, int LedSuit, int WinningCard, int WinningPlayer, int Points, uint Cards)
{
    public static TrickState Start(int leader) => new(leader, 0, -1, -1, -1, 0, 0);

    public int NextPlayer => (Leader + Count) & 3;
    public bool IsComplete => Count == 4;

    public TrickState Play(int card, ContractType ct)
    {
        int player = NextPlayer;
        int points = Rules.Points(card, ct);
        if (Count == 0)
            return new TrickState(Leader, 1, card >> 3, card, player, points, 1u << card);

        bool beats = Rules.Beats(card, WinningCard, ct);
        return new TrickState(Leader, Count + 1, LedSuit,
            beats ? card : WinningCard, beats ? player : WinningPlayer,
            Points + points, Cards | (1u << card));
    }
}
