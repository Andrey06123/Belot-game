using Belot.Core;

namespace Belot.Tests;

public class BiddingTests
{
    [Fact]
    public void Starts_right_of_dealer()
    {
        Assert.Equal(Seats.South, new Bidding(Seats.West).CurrentPlayer);
        Assert.Equal(Seats.North, new Bidding(Seats.East).CurrentPlayer);
    }

    [Fact]
    public void Bids_must_rise()
    {
        var b = new Bidding(Seats.West);
        b.Apply(Bid.Of(ContractType.Hearts));            // South
        Assert.False(b.IsLegal(Bid.Of(ContractType.Diamonds)));
        Assert.False(b.IsLegal(Bid.Of(ContractType.Hearts)));
        Assert.True(b.IsLegal(Bid.Of(ContractType.Spades)));
        Assert.Throws<InvalidOperationException>(() => b.Apply(Bid.Of(ContractType.Clubs)));
    }

    [Fact]
    public void Double_only_by_opponents_redouble_only_by_bidders()
    {
        var b = new Bidding(Seats.West);
        b.Apply(Bid.Of(ContractType.Hearts));            // South
        Assert.True(b.IsLegal(Bid.Double));              // East
        b.Apply(Bid.Pass);                                // East
        Assert.False(b.IsLegal(Bid.Double));             // North is partner
        b.Apply(Bid.Pass);                                // North
        b.Apply(Bid.Double);                              // West
        Assert.Equal(2, b.Multiplier);
        Assert.True(b.IsLegal(Bid.Redouble));            // South
        b.Apply(Bid.Pass);                                // South
        Assert.False(b.IsLegal(Bid.Redouble));           // East doubled side
        Assert.False(b.IsLegal(Bid.Double));
        b.Apply(Bid.Pass);                                // East
        b.Apply(Bid.Redouble);                            // North
        Assert.Equal(4, b.Multiplier);
    }

    [Fact]
    public void Higher_bid_cancels_double()
    {
        var b = new Bidding(Seats.West);
        b.Apply(Bid.Of(ContractType.Hearts));
        b.Apply(Bid.Double);
        b.Apply(Bid.Of(ContractType.NoTrumps));
        Assert.Equal(1, b.Multiplier);
        Assert.Equal(Seats.North, b.HighestBidder);
    }

    [Fact]
    public void Three_passes_end_four_passes_redeal()
    {
        var b = new Bidding(Seats.West);
        b.Apply(Bid.Of(ContractType.Clubs));
        b.Apply(Bid.Pass);
        b.Apply(Bid.Pass);
        Assert.False(b.IsFinished);
        b.Apply(Bid.Pass);
        Assert.True(b.IsFinished);
        Assert.Equal(new Contract(ContractType.Clubs, Seats.South), b.ToContract());

        var all = new Bidding(Seats.West);
        for (int i = 0; i < 3; i++) all.Apply(Bid.Pass);
        Assert.False(all.IsFinished);
        all.Apply(Bid.Pass);
        Assert.True(all.AllPassed);
    }
}
