namespace Belot.Core;

/// <summary>
/// Everything one player can see: their own cards and public information.
/// Bots only get this, never the <see cref="Deal"/>.
/// </summary>
public sealed class PlayerView
{
    public required int Seat { get; init; }
    public required int Dealer { get; init; }
    public required DealPhase Phase { get; init; }
    public required uint Hand { get; init; }
    public required IReadOnlyList<BidRecord> Bids { get; init; }
    public Contract? Contract { get; init; }
    public required IReadOnlyList<PlayRecord> Plays { get; init; }
    public required TrickState Trick { get; init; }
    public required IReadOnlyList<Declaration> Declarations { get; init; }
    public required IReadOnlyList<Declaration> Belots { get; init; }
    public required int[] HandSizes { get; init; }

    public int Team => Seat & 1;

    public uint PlayedCards
    {
        get
        {
            uint m = 0;
            foreach (var p in Plays) m |= p.Card.Mask;
            return m;
        }
    }

    public uint LegalCards => Contract == null ? 0 : Rules.LegalMask(Hand, Trick, Contract.Type);

    public Bidding ReplayBidding() => Bidding.Replay(Dealer, Bids);

    public List<Bid> LegalBids() => ReplayBidding().LegalBids();
}
