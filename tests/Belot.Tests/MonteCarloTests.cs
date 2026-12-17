using Belot.AI;
using Belot.Core;
using static Belot.Tests.T;

namespace Belot.Tests;

public class MonteCarloTests
{
    private static readonly uint[] OpenHands =
    {
        Cards("7C 8C 9C JH 9D KS QS 7D"),   // South
        Cards("10C KC 7H 8H 8D 10D JS AS"), // East
        Cards("JC QC AC 9H 10H JD QD 7S"),  // North
        Cards("QH KH AH KD AD 8S 9S 10S")   // West
    };

    private static Deal NewDeal(ContractType ct = ContractType.Hearts, uint[]? hands = null) =>
        Deal.FromHands(Seats.West, hands ?? OpenHands, new Contract(ct, Seats.South));

    private static void Play(Deal deal, string cards)
    {
        foreach (var c in cards.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            deal.PlayCard(Card.Parse(c));
    }

    [Fact]
    public void Knowledge_finds_voids()
    {
        var deal = NewDeal();
        // South 7C, East 10C wins, North JC; West has no clubs and plays a spade
        Play(deal, "7C 10C JC 8S");
        var k = Knowledge.From(deal.ViewFor(Seats.South));

        Assert.Equal(CardSet.SuitMask((int)Suit.Clubs), k.Excluded[Seats.West] & CardSet.SuitMask((int)Suit.Clubs));
        // partner East was winning, so West did not have to trump: hearts still possible
        Assert.Equal(0u, k.Excluded[Seats.West] & Cards("QH AH"));
    }

    [Fact]
    public void Knowledge_trump_limit_when_not_overtrumping()
    {
        var hands = new[]
        {
            Cards("AC KC QC JC 10C 9C 8C 7C"),
            Cards("10H 7S 8S 9S 10S JS QS KS"),
            Cards("7H 8H 7D 8D 9D 10D JD QD"),
            Cards("9H JH AH QH KH AS KD AD")
        };
        var deal = NewDeal(ContractType.Hearts, hands);
        // East has to trump the ace, North can't overtrump the 10 and throws a diamond
        Play(deal, "AC 10H 7D AS");
        var k = Knowledge.From(deal.ViewFor(Seats.South));

        Assert.Equal(Cards("9H JH AH"), k.Excluded[Seats.North] & Cards("9H JH AH"));
        Assert.Equal(0u, k.Excluded[Seats.North] & Cards("8H"));
        Assert.Equal(0u, k.Excluded[Seats.West] & Cards("9H JH"));
    }

    [Fact]
    public void Knowledge_uses_declarations_and_belot()
    {
        var deal = NewDeal();
        Play(deal, "JH");                    // South leads trump
        Play(deal, "8H");                    // East
        Play(deal, "9H");                    // North cannot beat the jack: any trump
        Play(deal, "KH");                    // West: belot (K+Q of hearts)
        var k = Knowledge.From(deal.ViewFor(Seats.South));
        Assert.NotEqual(0u, k.Known[Seats.West] & Cards("QH"));
        Assert.NotEqual(0u, k.Excluded[Seats.East] & Cards("QH"));
    }

    [Fact]
    public void Samples_respect_everything_known()
    {
        var rng = new Random(1);
        for (int game = 0; game < 40; game++)
        {
            var deal = new Deal(game & 3, rng.Next());
            deal.MakeBid(Bid.Of((ContractType)(game % 6)));
            for (int i = 0; i < 3; i++) deal.MakeBid(Bid.Pass);
            int stop = rng.Next(1, 28);
            for (int i = 0; i < stop; i++)
            {
                var legal = CardSet.Cards(deal.LegalCards()).ToList();
                deal.PlayCard(legal[rng.Next(legal.Count)]);
            }

            int seat = deal.CurrentPlayer;
            var k = Knowledge.From(deal.ViewFor(seat));

            // the real deal must satisfy what was deduced
            for (int p = 0; p < 4; p++)
            {
                Assert.Equal(k.Known[p], k.Known[p] & deal.Hand(p));
                Assert.Equal(0u, k.Excluded[p] & deal.Hand(p));
            }

            var hands = new uint[4];
            for (int s = 0; s < 20; s++)
            {
                Assert.True(DealSampler.TrySample(k, rng, hands));
                uint all = deal.PlayedCards;
                for (int p = 0; p < 4; p++)
                {
                    Assert.Equal(CardSet.Count(deal.Hand(p)), CardSet.Count(hands[p]));
                    Assert.Equal(k.Known[p], k.Known[p] & hands[p]);
                    if (p != seat) Assert.Equal(0u, k.Excluded[p] & hands[p]);
                    Assert.Equal(0u, all & hands[p]);
                    all |= hands[p];
                }
                Assert.Equal(uint.MaxValue, all);
                Assert.Equal(deal.Hand(seat), hands[seat]);
            }
        }
    }

    [Fact]
    public void Solver_matches_plain_minimax_in_endings()
    {
        var rng = new Random(7);
        var solver = new DoubleDummySolver(16);
        for (int i = 0; i < 60; i++)
        {
            var ct = (ContractType)(i % 6);
            var deal = new Deal(i & 3, rng.Next());
            deal.MakeBid(Bid.Of(ct));
            for (int b = 0; b < 3; b++) deal.MakeBid(Bid.Pass);
            int stop = 16 + rng.Next(0, 6);   // 3-4 tricks left, sometimes mid-trick
            for (int n = 0; n < stop; n++)
            {
                var legal = CardSet.Cards(deal.LegalCards()).ToList();
                deal.PlayCard(legal[rng.Next(legal.Count)]);
            }

            var hands = Enumerable.Range(0, 4).Select(deal.Hand).ToArray();
            solver.Prepare(ct, 0);
            solver.NewDecision();
            Assert.Equal(Minimax(hands, deal.Trick, ct), solver.Value(hands, deal.Trick));
        }
    }

    private static int Minimax(uint[] hands, TrickState t, ContractType ct)
    {
        if (t.Count == 4)
        {
            bool last = (hands[0] | hands[1] | hands[2] | hands[3]) == 0;
            int points = t.Points + (last ? 10 : 0);
            int gain = (t.WinningPlayer & 1) == 0 ? points : 0;
            return last ? gain : gain + Minimax(hands, TrickState.Start(t.WinningPlayer), ct);
        }
        int p = t.NextPlayer;
        bool max = (p & 1) == 0;
        int best = max ? int.MinValue : int.MaxValue;
        foreach (int c in CardSet.Indices(Rules.LegalMask(hands[p], t, ct)))
        {
            hands[p] &= ~(1u << c);
            int v = Minimax(hands, t.Play(c, ct), ct);
            hands[p] |= 1u << c;
            best = max ? Math.Max(best, v) : Math.Min(best, v);
        }
        return best;
    }

    [Fact]
    public void Bot_cannot_see_hidden_cards()
    {
        // same South hand, East and West hands swapped around: South sees exactly the same
        var other = new[] { OpenHands[0], OpenHands[3], OpenHands[2], OpenHands[1] };
        var viewA = NewDeal(hands: OpenHands).ViewFor(Seats.South);
        var viewB = NewDeal(hands: other).ViewFor(Seats.South);

        var settings = new MonteCarloSettings(12, 0, 20, 16);
        var botA = new MonteCarloBot("a", settings);
        var botB = new MonteCarloBot("b", settings);
        botA.Reset(5);
        botB.Reset(5);
        var a = botA.Analyze(viewA, default);
        var b = botB.Analyze(viewB, default);

        Assert.Equal(a.Best, b.Best);
        Assert.Equal(a.Values, b.Values);
    }

    [Fact]
    public void Bot_returns_legal_cards_and_bids()
    {
        var bots = Enumerable.Range(0, 4)
            .Select(_ => (IBot)new MonteCarloBot("m", new MonteCarloSettings(4, 0, 10, 14)))
            .ToArray();
        var game = new Game(3);
        for (int i = 0; i < 4; i++) GameRunner.PlayDeal(game, bots);   // throws on an illegal move
        Assert.InRange(game.History.Count, 0, 4);
    }

    [Fact]
    public void Hint_values_cover_every_legal_card()
    {
        var deal = NewDeal();
        var bot = new MonteCarloBot("h", new MonteCarloSettings(8, 0, 10, 16));
        var analysis = bot.Analyze(deal.ViewFor(Seats.South), default);
        Assert.Equal(CardSet.Cards(deal.LegalCards()).OrderBy(c => c.Index), analysis.Values.Keys.OrderBy(c => c.Index));
        Assert.Equal(8, analysis.Samples);
    }
}
