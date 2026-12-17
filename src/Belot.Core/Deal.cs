namespace Belot.Core;

public enum DealPhase { Bidding, Playing, Finished, AllPassed }

public sealed record PlayRecord(int Player, Card Card, int TrickIndex, bool Belot);

public sealed record CompletedTrick(int Leader, IReadOnlyList<Card> Cards, int Winner, int Points)
{
    /// <summary>Card played by <paramref name="seat"/>.</summary>
    public Card CardOf(int seat) => Cards[(seat - Leader + 4) & 3];
}

/// <summary>
/// One deal: 3+2 cards, bidding, 3 more cards, 8 tricks.
/// Holds the hidden hands - players only ever get a <see cref="PlayerView"/>.
/// </summary>
public sealed class Deal
{
    private readonly uint[] _hands = new uint[4];
    private readonly uint[] _rest = new uint[4];
    private readonly uint[] _startHands = new uint[4];
    private readonly bool[] _hasPlayed = new bool[4];
    private readonly List<PlayRecord> _plays = new();
    private readonly List<CompletedTrick> _tricks = new();
    private readonly List<Declaration> _declarations = new();
    private readonly List<Declaration> _belots = new();

    public Deal(int dealer, int seed)
    {
        Dealer = dealer;
        Seed = seed;
        Bidding = new Bidding(dealer);

        var deck = Enumerable.Range(0, 32).ToArray();
        new Random(seed).Shuffle(deck);

        int pos = 0;
        foreach (int count in new[] { 3, 2 })
        {
            for (int i = 1; i <= 4; i++)
            {
                int p = (dealer + i) & 3;
                for (int k = 0; k < count; k++) _hands[p] |= 1u << deck[pos++];
            }
        }
        for (int i = 1; i <= 4; i++)
        {
            int p = (dealer + i) & 3;
            for (int k = 0; k < 3; k++) _rest[p] |= 1u << deck[pos++];
        }
    }

    private Deal(int dealer, uint[] hands, Contract contract)
    {
        Dealer = dealer;
        Seed = -1;
        Bidding = new Bidding(dealer);
        hands.CopyTo(_hands, 0);
        StartPlay(contract);
    }

    /// <summary>A deal that starts at the first trick with known hands (simulations, tests).</summary>
    public static Deal FromHands(int dealer, uint[] hands, Contract contract) => new(dealer, hands, contract);

    public int Dealer { get; }
    public int Seed { get; }
    public DealPhase Phase { get; private set; }
    public Bidding Bidding { get; }
    public Contract? Contract { get; private set; }
    public TrickState Trick { get; private set; }
    public uint PlayedCards { get; private set; }

    public IReadOnlyList<PlayRecord> Plays => _plays;
    public IReadOnlyList<CompletedTrick> Tricks => _tricks;
    public IReadOnlyList<Declaration> Declarations => _declarations;
    public IReadOnlyList<Declaration> Belots => _belots;

    /// <summary>Card points won per team, including the last trick bonus (not doubled for No trumps).</summary>
    public int[] TrickPoints { get; } = new int[2];
    public int[] TricksWon { get; } = new int[2];

    public int CurrentPlayer => Phase == DealPhase.Bidding ? Bidding.CurrentPlayer : Trick.NextPlayer;

    public uint Hand(int seat) => _hands[seat];

    public void MakeBid(Bid bid)
    {
        if (Phase != DealPhase.Bidding) throw new InvalidOperationException("Bidding is over");
        Bidding.Apply(bid);
        if (Bidding.AllPassed)
        {
            Phase = DealPhase.AllPassed;
        }
        else if (Bidding.IsFinished)
        {
            for (int p = 0; p < 4; p++) _hands[p] |= _rest[p];
            StartPlay(Bidding.ToContract()!);
        }
    }

    private void StartPlay(Contract contract)
    {
        Contract = contract;
        _hands.CopyTo(_startHands, 0);
        Trick = TrickState.Start(Seats.Next(Dealer));
        Phase = DealPhase.Playing;
    }

    public uint LegalCards() =>
        Phase == DealPhase.Playing ? Rules.LegalMask(_hands[CurrentPlayer], Trick, Contract!.Type) : 0;

    /// <summary>Plays a card for the current player. Returns true when it completed a trick.</summary>
    public bool PlayCard(Card card)
    {
        int c = card.Index;
        if ((LegalCards() & (1u << c)) == 0)
            throw new InvalidOperationException($"{card} is not a legal card for {Seats.Name(CurrentPlayer)}");

        int p = CurrentPlayer;
        var ct = Contract!.Type;

        if (!_hasPlayed[p])
        {
            // declarations are announced with the first card
            _hasPlayed[p] = true;
            _declarations.AddRange(Core.Declarations.Find(_startHands[p], p, ct));
        }

        bool belot = Rules.IsBelot(_hands[p], c, Trick, ct);
        if (belot)
        {
            uint pair = (1u << (c & ~7 | (int)Rank.Queen)) | (1u << (c & ~7 | (int)Rank.King));
            _belots.Add(new Declaration(p, DeclarationKind.Belot, pair, 20, 2, (int)Rank.King, c >> 3));
        }

        _hands[p] &= ~(1u << c);
        PlayedCards |= 1u << c;
        _plays.Add(new PlayRecord(p, card, _tricks.Count, belot));
        Trick = Trick.Play(c, ct);

        if (!Trick.IsComplete) return false;

        int winner = Trick.WinningPlayer;
        int points = Trick.Points;
        bool last = _tricks.Count == 7;
        if (last) points += 10;
        TrickPoints[winner & 1] += points;
        TricksWon[winner & 1]++;

        var cards = _plays.Skip(_plays.Count - 4).Select(r => r.Card).ToArray();
        _tricks.Add(new CompletedTrick(Trick.Leader, cards, winner, points));
        Trick = TrickState.Start(winner);
        if (last) Phase = DealPhase.Finished;
        return true;
    }

    /// <summary>What <paramref name="seat"/> is allowed to know.</summary>
    public PlayerView ViewFor(int seat) => new()
    {
        Seat = seat,
        Dealer = Dealer,
        Phase = Phase,
        Hand = _hands[seat],
        Bids = Bidding.History.ToArray(),
        Contract = Contract,
        Plays = _plays.ToArray(),
        Trick = Trick,
        Declarations = _declarations.ToArray(),
        Belots = _belots.ToArray(),
        HandSizes = _hands.Select(CardSet.Count).ToArray()
    };
}
