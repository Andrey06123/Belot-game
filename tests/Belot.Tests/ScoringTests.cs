using Belot.Core;

namespace Belot.Tests;

public class ScoringTests
{
    private static readonly Declaration[] None = Array.Empty<Declaration>();

    private static DealScore Score(ContractType ct, int bidder, int[] points, int multiplier = 1,
        int[]? tricks = null, IEnumerable<Declaration>? decl = null, IEnumerable<Declaration>? belots = null, int hanging = 0) =>
        Scoring.Score(new Contract(ct, bidder, multiplier), points, tricks ?? new[] { 4, 4 }, decl ?? None, belots ?? None, hanging);

    [Theory]
    [InlineData(66, ContractType.Hearts, 7)]
    [InlineData(65, ContractType.Hearts, 6)]
    [InlineData(69, ContractType.Hearts, 7)]
    [InlineData(134, ContractType.AllTrumps, 14)]
    [InlineData(133, ContractType.AllTrumps, 13)]
    [InlineData(125, ContractType.NoTrumps, 13)]
    [InlineData(124, ContractType.NoTrumps, 12)]
    public void Rounding(int raw, ContractType ct, int expected) =>
        Assert.Equal(expected, Scoring.ToGamePoints(raw, ct));

    [Fact]
    public void Both_on_rounding_digit_only_lower_rounds_up()
    {
        Assert.Equal((9, 7), Scoring.ToGamePoints(96, 66, ContractType.Spades));
        Assert.Equal((13, 13), Scoring.ToGamePoints(134, 124, ContractType.AllTrumps));
        Assert.Equal((13, 13), Scoring.ToGamePoints(125, 135, ContractType.NoTrumps));
        Assert.Equal((10, 6), Scoring.ToGamePoints(100, 62, ContractType.Spades));
    }

    [Fact]
    public void Contract_made()
    {
        var s = Score(ContractType.Hearts, Seats.South, new[] { 100, 62 });
        Assert.Equal(new[] { 10, 6 }, s.GamePoints);
        Assert.Equal("Made", s.Outcome);
    }

    [Fact]
    public void Contract_down_defenders_take_everything()
    {
        var s = Score(ContractType.Hearts, Seats.South, new[] { 70, 92 },
            decl: new[] { new Declaration(0, DeclarationKind.FourOfAKind, 0, 100, 4, (int)Rank.Ace, -1) },
            belots: new[] { new Declaration(1, DeclarationKind.Belot, 0, 20, 2, (int)Rank.King, 2) });
        // bidders 70 + 100 = 170, defenders 92 + 20 = 112 -> made actually
        Assert.Equal("Made", s.Outcome);

        var down = Score(ContractType.Hearts, Seats.South, new[] { 60, 102 },
            decl: new[] { new Declaration(0, DeclarationKind.Sequence, 0, 20, 3, (int)Rank.King, 0) });
        // 80 vs 102 -> defenders get 182
        Assert.Equal(new[] { 0, 18 }, down.GamePoints);
        Assert.Equal("Down", down.Outcome);
    }

    [Fact]
    public void Equal_points_hang()
    {
        var s = Score(ContractType.Hearts, Seats.East, new[] { 81, 81 });
        Assert.Equal(new[] { 8, 0 }, s.GamePoints);
        Assert.Equal(8, s.HangingOut);

        // the next deal's winner takes the hanging points
        var next = Score(ContractType.Clubs, Seats.South, new[] { 100, 62 }, hanging: 8);
        Assert.Equal(new[] { 18, 6 }, next.GamePoints);
        Assert.Equal(0, next.HangingOut);

        var nextDown = Score(ContractType.Clubs, Seats.South, new[] { 62, 100 }, hanging: 8);
        Assert.Equal(new[] { 0, 24 }, nextDown.GamePoints);
    }

    [Fact]
    public void Double_and_redouble()
    {
        Assert.Equal(new[] { 32, 0 }, Score(ContractType.Hearts, Seats.South, new[] { 100, 62 }, 2).GamePoints);
        Assert.Equal(new[] { 0, 32 }, Score(ContractType.Hearts, Seats.South, new[] { 62, 100 }, 2).GamePoints);
        Assert.Equal(new[] { 64, 0 }, Score(ContractType.Hearts, Seats.South, new[] { 100, 62 }, 4).GamePoints);
    }

    [Fact]
    public void Valat_gets_90()
    {
        var s = Score(ContractType.Hearts, Seats.South, new[] { 162, 0 }, tricks: new[] { 8, 0 });
        Assert.Equal(252, s.Raw[0]);
        Assert.Equal(new[] { 25, 0 }, s.GamePoints);
        Assert.Equal(0, s.ValatTeam);
    }

    [Fact]
    public void No_trumps_points_are_doubled()
    {
        var s = Score(ContractType.NoTrumps, Seats.South, new[] { 80, 50 });
        Assert.Equal(new[] { 160, 100 }, s.Raw);
        Assert.Equal(new[] { 16, 10 }, s.GamePoints);
    }

    [Fact]
    public void Declarations_and_belot_are_added()
    {
        var s = Score(ContractType.Spades, Seats.South, new[] { 90, 72 },
            decl: new[] { new Declaration(2, DeclarationKind.Sequence, 0, 50, 4, (int)Rank.King, 0) },
            belots: new[] { new Declaration(1, DeclarationKind.Belot, 0, 20, 2, (int)Rank.King, 3) });
        Assert.Equal(new[] { 140, 92 }, s.Raw);
        Assert.Equal(new[] { 14, 9 }, s.GamePoints);
    }

    [Theory]
    [InlineData(151, 100, false, 0)]
    [InlineData(140, 152, false, 1)]
    [InlineData(160, 160, false, -1)]
    [InlineData(170, 100, true, -1)]
    [InlineData(150, 120, false, -1)]
    public void Game_end(int a, int b, bool valat, int winner) =>
        Assert.Equal(winner, Game.WinnerOf(a, b, valat));
}
