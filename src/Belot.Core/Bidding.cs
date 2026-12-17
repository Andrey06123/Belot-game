namespace Belot.Core;

/// <summary>
/// Bidding starts right of the dealer. A contract must be higher than the current one and
/// cancels any double. Double only against the opponents, redouble only after a double
/// of your own contract. Three passes after a bid end it; four passes mean a redeal.
/// </summary>
public sealed class Bidding
{
    private readonly List<BidRecord> _history = new();

    public Bidding(int dealer)
    {
        Dealer = dealer;
        CurrentPlayer = Seats.Next(dealer);
    }

    public int Dealer { get; }
    public int CurrentPlayer { get; private set; }
    public IReadOnlyList<BidRecord> History => _history;

    public ContractType? Highest { get; private set; }
    public int HighestBidder { get; private set; } = -1;
    public int Multiplier { get; private set; } = 1;
    public int Passes { get; private set; }

    public bool AllPassed => Highest == null && Passes >= 4;
    public bool IsFinished => AllPassed || (Highest != null && Passes >= 3);

    public static Bidding Replay(int dealer, IEnumerable<BidRecord> history)
    {
        var b = new Bidding(dealer);
        foreach (var r in history) b.Apply(r.Bid);
        return b;
    }

    public bool IsLegal(Bid bid)
    {
        if (IsFinished) return false;
        int p = CurrentPlayer;
        return bid.Kind switch
        {
            BidKind.Pass => true,
            BidKind.Contract => Highest == null || bid.Contract > Highest.Value,
            BidKind.Double => Highest != null && Multiplier == 1 && !Seats.SameTeam(p, HighestBidder),
            BidKind.Redouble => Highest != null && Multiplier == 2 && Seats.SameTeam(p, HighestBidder),
            _ => false
        };
    }

    public List<Bid> LegalBids()
    {
        var bids = new List<Bid>();
        if (IsFinished) return bids;
        bids.Add(Bid.Pass);
        foreach (ContractType ct in Enum.GetValues<ContractType>())
            if (IsLegal(Bid.Of(ct))) bids.Add(Bid.Of(ct));
        if (IsLegal(Bid.Double)) bids.Add(Bid.Double);
        if (IsLegal(Bid.Redouble)) bids.Add(Bid.Redouble);
        return bids;
    }

    public void Apply(Bid bid)
    {
        if (!IsLegal(bid))
            throw new InvalidOperationException($"{Seats.Name(CurrentPlayer)} can't bid {bid}");

        int p = CurrentPlayer;
        _history.Add(new BidRecord(p, bid));
        switch (bid.Kind)
        {
            case BidKind.Pass:
                Passes++;
                break;
            case BidKind.Contract:
                Highest = bid.Contract;
                HighestBidder = p;
                Multiplier = 1;
                Passes = 0;
                break;
            case BidKind.Double:
                Multiplier = 2;
                Passes = 0;
                break;
            case BidKind.Redouble:
                Multiplier = 4;
                Passes = 0;
                break;
        }
        CurrentPlayer = Seats.Next(p);
    }

    public Contract? ToContract() =>
        Highest == null ? null : new Contract(Highest.Value, HighestBidder, Multiplier);
}
