using Belot.Core;

namespace Belot.Tests;

public class DealTests
{
    [Fact]
    public void Deals_five_cards_then_three_more()
    {
        var deal = new Deal(Seats.West, 42);
        for (int p = 0; p < 4; p++) Assert.Equal(5, CardSet.Count(deal.Hand(p)));

        deal.MakeBid(Bid.Of(ContractType.Spades));
        for (int i = 0; i < 3; i++) deal.MakeBid(Bid.Pass);

        Assert.Equal(DealPhase.Playing, deal.Phase);
        uint all = 0;
        for (int p = 0; p < 4; p++)
        {
            Assert.Equal(8, CardSet.Count(deal.Hand(p)));
            all |= deal.Hand(p);
        }
        Assert.Equal(uint.MaxValue, all);
        Assert.Equal(Seats.South, deal.CurrentPlayer);
    }

    [Fact]
    public void Same_seed_same_deal()
    {
        var a = new Deal(Seats.North, 1234);
        var b = new Deal(Seats.North, 1234);
        for (int p = 0; p < 4; p++) Assert.Equal(a.Hand(p), b.Hand(p));
        Assert.NotEqual(a.Hand(0), new Deal(Seats.North, 1235).Hand(0));
    }

    [Fact]
    public void All_pass_is_a_redeal()
    {
        var deal = new Deal(Seats.West, 7);
        for (int i = 0; i < 4; i++) deal.MakeBid(Bid.Pass);
        Assert.Equal(DealPhase.AllPassed, deal.Phase);
    }

    [Theory]
    [InlineData(ContractType.Hearts, 162)]
    [InlineData(ContractType.NoTrumps, 130)]
    [InlineData(ContractType.AllTrumps, 258)]
    public void Random_legal_play_adds_up(ContractType ct, int total)
    {
        var rng = new Random(5);
        for (int game = 0; game < 300; game++)
        {
            var deal = new Deal(game & 3, rng.Next());
            deal.MakeBid(Bid.Of(ct));
            for (int i = 0; i < 3; i++) deal.MakeBid(Bid.Pass);

            while (deal.Phase == DealPhase.Playing)
            {
                var legal = CardSet.Cards(deal.LegalCards()).ToList();
                Assert.NotEmpty(legal);
                deal.PlayCard(legal[rng.Next(legal.Count)]);
            }

            Assert.Equal(total, deal.TrickPoints[0] + deal.TrickPoints[1]);
            Assert.Equal(8, deal.TricksWon[0] + deal.TricksWon[1]);
            if (ct == ContractType.NoTrumps) Assert.Empty(deal.Declarations);
        }
    }

    [Fact]
    public void Illegal_card_is_rejected()
    {
        var deal = Deal.FromHands(Seats.West, new[]
        {
            CardSet.Parse("7C 8C 9C 10C JC QC KC AC"),
            CardSet.Parse("7D 8D 9D 10D JD QD KD AD"),
            CardSet.Parse("7H 8H 9H 10H JH QH KH AH"),
            CardSet.Parse("7S 8S 9S 10S JS QS KS AS")
        }, new Contract(ContractType.Hearts, Seats.South));

        deal.PlayCard(Card.Parse("AC"));
        // East has no clubs and South (opponent) is winning: must trump, has none -> anything
        deal.PlayCard(Card.Parse("7D"));
        // North has only hearts (trumps), partner winning -> anything
        Assert.Throws<InvalidOperationException>(() => deal.PlayCard(Card.Parse("AS")));
    }

    [Fact]
    public void Declarations_and_belot_are_recorded()
    {
        var deal = Deal.FromHands(Seats.West, new[]
        {
            CardSet.Parse("7C 8C 9C 10C JC QC KC AC"),
            CardSet.Parse("7D 8D 9D 10D JD QD KD AD"),
            CardSet.Parse("7H 8H 9H 10H JH QH KH AH"),
            CardSet.Parse("7S 8S 9S 10S JS QS KS AS")
        }, new Contract(ContractType.Hearts, Seats.South));

        deal.PlayCard(Card.Parse("AC"));
        deal.PlayCard(Card.Parse("7D"));
        deal.PlayCard(Card.Parse("KH"));
        Assert.Single(deal.Belots);
        Assert.Equal(Seats.North, deal.Belots[0].Player);
        Assert.Equal(120, deal.Declarations.Where(d => d.Player == Seats.South).Sum(d => d.Points));
    }

    [Fact]
    public void View_only_shows_own_hand()
    {
        var deal = new Deal(Seats.West, 99);
        var view = deal.ViewFor(Seats.East);
        Assert.Equal(deal.Hand(Seats.East), view.Hand);
        Assert.Equal(new[] { 5, 5, 5, 5 }, view.HandSizes);
    }
}
