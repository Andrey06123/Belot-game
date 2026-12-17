using Belot.Core;
using static Belot.Tests.T;

namespace Belot.Tests;

public class DeclarationTests
{
    private static List<Declaration> Find(string hand, ContractType ct = ContractType.Hearts) =>
        Declarations.Find(Cards(hand), Seats.South, ct);


    [Fact]
    public void Sequences()
    {
        Assert.Equal(20, Find("7C 8C 9C AD 10S 7H QH 8S").Sum(d => d.Points));
        Assert.Equal(50, Find("7C 8C 9C 10C AD 10S 7H 8S").Sum(d => d.Points));
        Assert.Equal(100, Find("9C 10C JC QC KC AD 7H 8S").Sum(d => d.Points));
        Assert.Equal(100, Find("8C 9C 10C JC QC KC 7H 8S").Sum(d => d.Points));
        Assert.Equal(40, Find("7C 8C 9C 7D 8D 9D AH 10S").Sum(d => d.Points));
    }

    [Fact]
    public void Eight_in_a_row_is_quint_and_tierce()
    {
        var d = Find("7C 8C 9C 10C JC QC KC AC");
        Assert.Equal(120, d.Sum(x => x.Points));
        Assert.Contains(d, x => x.Length == 5 && x.TopRank == (int)Rank.Ace);
    }

    [Fact]
    public void Four_of_a_kind()
    {
        Assert.Equal(200, Find("JC JD JH JS 7C 9D AH 8S").Single().Points);
        Assert.Equal(150, Find("9C 9D 9H 9S 7C JD AH 8S").Single().Points);
        Assert.Equal(100, Find("AC AD AH AS 7C JD 9H 8S").Single().Points);
        Assert.Equal(100, Find("QC QD QH QS 7C JD 9H 8S").Single().Points);
        Assert.Empty(Find("7C 7D 7H 7S 9C JD AH 10S"));
        Assert.Empty(Find("8C 8D 8H 8S 10C JD AH QS"));
    }

    [Fact]
    public void Card_counts_only_once()
    {
        // four jacks + 9-10-J of clubs: jacks (200) beat the tierce, JC can't be used twice
        var d = Find("JC JD JH JS 9C 10C 7D AH");
        Assert.Single(d);
        Assert.Equal(200, d[0].Points);

        // four queens (100) or the 10-A quint of diamonds (100), not both
        var d2 = Find("QC QH QS QD 10D JD KD AD");
        Assert.Single(d2);
        Assert.Equal(100, d2[0].Points);
    }

    [Fact]
    public void Nothing_in_no_trumps()
    {
        Assert.Empty(Find("JC JD JH JS 7C 8C 9C AH", ContractType.NoTrumps));
    }

    [Fact]
    public void Best_sequence_wins_only_for_its_team()
    {
        var ct = ContractType.Hearts;
        var all = new List<Declaration>();
        all.AddRange(Declarations.Find(Cards("7C 8C 9C 10C AD 10S 7H 8S"), Seats.South, ct)); // quarte
        all.AddRange(Declarations.Find(Cards("9D 10D JD AC 7S 8S QH KH"), Seats.East, ct));    // tierce
        all.AddRange(Declarations.Find(Cards("JS QS KS AH 9H 10H 7D 8D"), Seats.North, ct));   // tierce
        Assert.Equal(0, Declarations.SequenceWinner(all, ct));
        Assert.Equal(new[] { 70, 0 }, Declarations.Score(all, ct));
    }

    [Fact]
    public void Sequence_tie_breaks()
    {
        var ct = ContractType.Spades;
        var higherTop = new List<Declaration>
        {
            new(0, DeclarationKind.Sequence, 0, 20, 3, (int)Rank.King, 0),
            new(1, DeclarationKind.Sequence, 0, 20, 3, (int)Rank.Ace, 1)
        };
        Assert.Equal(1, Declarations.SequenceWinner(higherTop, ct));

        var trumpWins = new List<Declaration>
        {
            new(0, DeclarationKind.Sequence, 0, 20, 3, (int)Rank.King, (int)Suit.Spades),
            new(1, DeclarationKind.Sequence, 0, 20, 3, (int)Rank.King, (int)Suit.Hearts)
        };
        Assert.Equal(0, Declarations.SequenceWinner(trumpWins, ct));

        var tie = new List<Declaration>
        {
            new(0, DeclarationKind.Sequence, 0, 20, 3, (int)Rank.King, (int)Suit.Clubs),
            new(1, DeclarationKind.Sequence, 0, 20, 3, (int)Rank.King, (int)Suit.Hearts)
        };
        Assert.Equal(-1, Declarations.SequenceWinner(tie, ct));
        Assert.Equal(new[] { 0, 0 }, Declarations.Score(tie, ct));
    }

    [Fact]
    public void Four_of_a_kind_counts_for_both_teams()
    {
        var ct = ContractType.Hearts;
        var all = new List<Declaration>
        {
            new(0, DeclarationKind.FourOfAKind, 0, 200, 4, (int)Rank.Jack, -1),
            new(1, DeclarationKind.FourOfAKind, 0, 100, 4, (int)Rank.Ace, -1),
            new(1, DeclarationKind.Sequence, 0, 20, 3, (int)Rank.King, 0)
        };
        Assert.Equal(new[] { 200, 120 }, Declarations.Score(all, ct));
    }
}
