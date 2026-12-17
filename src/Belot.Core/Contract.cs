namespace Belot.Core;

/// <summary>In bidding order. The first four values match <see cref="Suit"/>.</summary>
public enum ContractType { Clubs, Diamonds, Hearts, Spades, NoTrumps, AllTrumps }

public sealed record Contract(ContractType Type, int Bidder, int Multiplier = 1)
{
    public int Team => Bidder & 1;
    public bool IsSuit => Type < ContractType.NoTrumps;
    public int TrumpSuit => IsSuit ? (int)Type : -1;

    public static string Name(ContractType type) => type switch
    {
        ContractType.NoTrumps => "No trumps",
        ContractType.AllTrumps => "All trumps",
        _ => type.ToString()
    };

    public override string ToString()
    {
        string s = $"{Name(Type)} ({Seats.Name(Bidder)})";
        return Multiplier switch { 2 => s + " doubled", 4 => s + " redoubled", _ => s };
    }
}

public enum BidKind { Pass, Contract, Double, Redouble }

public readonly record struct Bid(BidKind Kind, ContractType Contract = ContractType.Clubs)
{
    public static readonly Bid Pass = new(BidKind.Pass);
    public static readonly Bid Double = new(BidKind.Double);
    public static readonly Bid Redouble = new(BidKind.Redouble);

    public static Bid Of(ContractType type) => new(BidKind.Contract, type);

    public override string ToString() => Kind switch
    {
        BidKind.Contract => Core.Contract.Name(Contract),
        _ => Kind.ToString()
    };
}

public readonly record struct BidRecord(int Player, Bid Bid);
