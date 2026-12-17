using Belot.Core;

namespace Belot.AI;

/// <summary>Plays deals and games between bots without any UI.</summary>
public static class GameRunner
{
    /// <returns>null when everybody passed</returns>
    public static DealResult? PlayDeal(Game game, IReadOnlyList<IBot> bots, CancellationToken token = default)
    {
        var deal = game.StartDeal();
        for (int s = 0; s < 4; s++) bots[s].Reset(unchecked(deal.Seed * 31 + s));

        while (deal.Phase == DealPhase.Bidding)
        {
            token.ThrowIfCancellationRequested();
            int p = deal.CurrentPlayer;
            deal.MakeBid(bots[p].ChooseBid(deal.ViewFor(p), token));
        }

        if (deal.Phase == DealPhase.AllPassed)
        {
            game.SkipDeal();
            return null;
        }

        while (deal.Phase == DealPhase.Playing)
        {
            token.ThrowIfCancellationRequested();
            int p = deal.CurrentPlayer;
            deal.PlayCard(bots[p].ChooseCard(deal.ViewFor(p), token));
        }
        return game.FinishDeal(deal);
    }

    public static Game PlayGame(int seed, IReadOnlyList<IBot> bots, int firstDealer = Seats.West,
        CancellationToken token = default)
    {
        var game = new Game(seed, firstDealer);
        int guard = 0;
        while (!game.IsOver && guard++ < 1000)
            PlayDeal(game, bots, token);
        return game;
    }
}
