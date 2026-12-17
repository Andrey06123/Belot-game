using Belot.Core;
using static Belot.Tests.T;

namespace Belot.Tests;

public class LegalMoveTests
{
    // seats: South 0 leads, East 1, North 2 (partner of South), West 3

    [Fact]
    public void Leader_can_play_anything()
    {
        var t = Trick(Seats.South, ContractType.Hearts);
        Assert.Equal(Sorted("7C AH JS"), Legal("7C AH JS", t, ContractType.Hearts));
    }

    [Fact]
    public void Must_follow_suit()
    {
        var t = Trick(Seats.South, ContractType.Hearts, "AC");
        Assert.Equal(Sorted("7C KC"), Legal("7C KC JH 9S", t, ContractType.Hearts));
    }

    [Fact]
    public void No_need_to_beat_in_plain_suit()
    {
        var t = Trick(Seats.South, ContractType.Hearts, "10C");
        Assert.Equal(Sorted("7C AC"), Legal("7C AC", t, ContractType.Hearts));
    }

    [Fact]
    public void Trump_led_must_go_higher()
    {
        // trump order J 9 A 10 K Q 8 7
        var t = Trick(Seats.South, ContractType.Hearts, "AH");
        Assert.Equal(Sorted("9H JH"), Legal("7H 9H JH KC", t, ContractType.Hearts));
    }

    [Fact]
    public void Trump_led_must_go_higher_even_over_partner()
    {
        var t = Trick(Seats.South, ContractType.Hearts, "AH 7H");
        Assert.Equal(Sorted("9H"), Legal("8H 9H", t, ContractType.Hearts));
    }

    [Fact]
    public void Trump_led_cannot_beat_plays_any_trump()
    {
        var t = Trick(Seats.South, ContractType.Hearts, "JH");
        Assert.Equal(Sorted("7H 9H"), Legal("7H 9H AC", t, ContractType.Hearts));
    }

    [Fact]
    public void Void_and_opponent_winning_must_trump()
    {
        var t = Trick(Seats.South, ContractType.Hearts, "AC");
        Assert.Equal(Sorted("7H QH"), Legal("7H QH 8D AS", t, ContractType.Hearts));
    }

    [Fact]
    public void Void_and_partner_winning_plays_anything()
    {
        var t = Trick(Seats.South, ContractType.Hearts, "AC 7C");
        Assert.Equal(Sorted("7H 8D AS"), Legal("7H 8D AS", t, ContractType.Hearts));
    }

    [Fact]
    public void Must_overtrump_opponent()
    {
        // South leads AC, East trumps with QH, North is void
        var t = Trick(Seats.South, ContractType.Hearts, "AC QH");
        Assert.Equal(Sorted("KH 10H"), Legal("8H KH 10H 7D", t, ContractType.Hearts));
    }

    [Fact]
    public void Cannot_overtrump_plays_anything()
    {
        var t = Trick(Seats.South, ContractType.Hearts, "AC JH");
        Assert.Equal(Sorted("8H 9H 7D"), Legal("8H 9H 7D", t, ContractType.Hearts));
    }

    [Fact]
    public void Must_overtrump_after_previous_overtrump()
    {
        // East leads, North trumps with 7H, West must overtrump, then South has to beat West
        var t = Trick(Seats.East, ContractType.Hearts, "AC 7H");
        Assert.Equal(Sorted("9H"), Legal("9H 8D", t, ContractType.Hearts));

        var t2 = Trick(Seats.East, ContractType.Hearts, "AC 7H 8H");
        Assert.Equal(Sorted("JH"), Legal("JH 7D", t2, ContractType.Hearts));
    }

    [Fact]
    public void Partner_trumped_no_need_to_overtrump()
    {
        // West leads, South trumps, East discards, North may play anything
        var t = Trick(Seats.West, ContractType.Hearts, "AC 10H 7D");
        Assert.Equal(Sorted("JH 8D"), Legal("JH 8D", t, ContractType.Hearts));
    }

    [Fact]
    public void No_trumps_only_follow_suit()
    {
        var t = Trick(Seats.South, ContractType.NoTrumps, "10C");
        Assert.Equal(Sorted("7C 8C"), Legal("7C 8C AD", t, ContractType.NoTrumps));
        var t2 = Trick(Seats.South, ContractType.NoTrumps, "10C");
        Assert.Equal(Sorted("AD JS"), Legal("AD JS", t2, ContractType.NoTrumps));
    }

    [Fact]
    public void All_trumps_must_beat_led_suit()
    {
        var t = Trick(Seats.South, ContractType.AllTrumps, "AC");
        Assert.Equal(Sorted("9C JC"), Legal("7C 9C JC AD", t, ContractType.AllTrumps));
    }

    [Fact]
    public void All_trumps_void_plays_anything()
    {
        var t = Trick(Seats.South, ContractType.AllTrumps, "AC");
        Assert.Equal(Sorted("JD 7S"), Legal("JD 7S", t, ContractType.AllTrumps));
    }

    [Fact]
    public void Trick_winner_and_points()
    {
        var t = Trick(Seats.South, ContractType.Spades, "AC 10C 7S KC");
        Assert.Equal(Seats.North, t.WinningPlayer);
        Assert.Equal(11 + 10 + 0 + 4, t.Points);

        var nt = Trick(Seats.South, ContractType.NoTrumps, "KC AC JS 10C");
        Assert.Equal(Seats.East, nt.WinningPlayer);
    }

    [Fact]
    public void Belot_only_in_trumps_or_led_suit_in_all_trumps()
    {
        uint hand = Cards("KH QH KC QC");
        Assert.True(Rules.IsBelot(hand, C("KH"), TrickState.Start(0), ContractType.Hearts));
        Assert.False(Rules.IsBelot(hand, C("KC"), TrickState.Start(0), ContractType.Hearts));
        Assert.False(Rules.IsBelot(hand, C("KH"), TrickState.Start(0), ContractType.NoTrumps));

        Assert.True(Rules.IsBelot(hand, C("QC"), TrickState.Start(0), ContractType.AllTrumps));
        var spadeLed = Trick(Seats.West, ContractType.AllTrumps, "7S");
        Assert.False(Rules.IsBelot(hand, C("QC"), spadeLed, ContractType.AllTrumps));
        Assert.False(Rules.IsBelot(Cards("KH"), C("KH"), TrickState.Start(0), ContractType.Hearts));
    }
}
