using Belot.AI;
using Belot.Core;
using static Belot.Tests.T;

namespace Belot.Tests;

public class HeuristicBotTests
{
    private static string Play(string hand, TrickState trick, ContractType ct, string played = "", int bidderTeam = 0)
    {
        uint h = Cards(hand);
        uint p = Cards(played) | trick.Cards;
        int c = HeuristicPlay.ChooseCard(h, Rules.LegalMask(h, trick, ct), trick, ct, trick.NextPlayer, p, bidderTeam);
        return Card.FromIndex(c).ToString();
    }

    [Fact]
    public void Gives_points_to_partner_on_last_card()
    {
        // West leads, South wins with AC, East follows: North plays last and gives the 10
        var t = Trick(Seats.West, ContractType.Hearts, "7C AC 8C");
        Assert.Equal(Card.Parse("10C").ToString(), Play("10C KC 7D", t, ContractType.Hearts));
    }

    [Fact]
    public void Plays_cheap_when_it_cannot_win()
    {
        var t = Trick(Seats.West, ContractType.Spades, "AC");
        Assert.Equal(Card.Parse("7C").ToString(), Play("7C KC 10D", t, ContractType.Spades));
    }

    [Fact]
    public void Wins_last_with_the_lowest_card_that_does_it()
    {
        var t = Trick(Seats.East, ContractType.NoTrumps, "KC 7C QC");
        Assert.Equal(Card.Parse("10C").ToString(), Play("AC 10C 8D", t, ContractType.NoTrumps));
    }

    [Fact]
    public void Declarer_pulls_trumps_with_the_jack()
    {
        var t = Trick(Seats.South, ContractType.Hearts);
        Assert.Equal(Card.Parse("JH").ToString(), Play("JH 7H AC 8D", t, ContractType.Hearts));
    }

    [Fact]
    public void Defender_cashes_an_ace()
    {
        var t = Trick(Seats.South, ContractType.Hearts);
        Assert.Equal(Card.Parse("AC").ToString(), Play("7H AC 8D 9D", t, ContractType.Hearts, bidderTeam: 1));
    }

    [Fact]
    public void Bids_a_strong_suit_and_passes_a_weak_hand()
    {
        Assert.True(HeuristicBidding.Strength(Cards("JH 9H AH 7C 8D"), ContractType.Hearts) >= 6.5);
        Assert.True(HeuristicBidding.Strength(Cards("7H 8C 9D QS KC"), ContractType.Hearts) < 6.5);
        Assert.True(HeuristicBidding.Strength(Cards("JH JS 9S 7C 8D"), ContractType.AllTrumps) >= 6);
        Assert.True(HeuristicBidding.Strength(Cards("AH AS AC 7C 8D"), ContractType.NoTrumps) >= 6);
    }

    [Fact]
    public void Easy_bots_beat_random_bots()
    {
        var result = Arena.Run(200, () => new HeuristicBot(), () => new RandomBot(), seed: 3);
        Assert.Equal(200, result.Games);
        Assert.True(result.WinRateA > 0.75, $"win rate {result.WinRateA:P0}");
    }

    [Fact]
    public void Arena_is_repeatable()
    {
        var a = Arena.Run(20, () => new HeuristicBot(), () => new HeuristicBot(), seed: 11, parallelism: 1);
        var b = Arena.Run(20, () => new HeuristicBot(), () => new HeuristicBot(), seed: 11, parallelism: 4);
        Assert.Equal(a.PointsA, b.PointsA);
        Assert.Equal(a.PointsB, b.PointsB);
    }
}
