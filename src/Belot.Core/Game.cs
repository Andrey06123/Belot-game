namespace Belot.Core;

public sealed record DealResult(int Number, int Seed, int Dealer, Contract Contract, DealScore Score, int[] Totals);

/// <summary>A game to 151. Deal seeds come from the game seed, so every deal can be replayed.</summary>
public sealed class Game
{
    public const int TargetScore = 151;

    private readonly Random _seeds;
    private readonly List<DealResult> _history = new();

    public Game(int seed, int firstDealer = Seats.West)
    {
        Seed = seed;
        Dealer = firstDealer;
        _seeds = new Random(seed);
    }

    public int Seed { get; }
    public int Dealer { get; private set; }
    public int[] Scores { get; } = new int[2];
    public int Hanging { get; private set; }
    public int DealNumber { get; private set; }
    public IReadOnlyList<DealResult> History => _history;
    public bool IsOver => Winner >= 0;
    public int Winner { get; private set; } = -1;

    public Deal StartDeal(int? seed = null)
    {
        int dealSeed = seed ?? _seeds.Next();
        return new Deal(Dealer, dealSeed);
    }

    /// <summary>Everybody passed: the next player deals.</summary>
    public void SkipDeal() => Dealer = Seats.Next(Dealer);

    /// <summary>First to 151 wins, but not on a valat deal and not on a tie.</summary>
    public static int WinnerOf(int a, int b, bool valatDeal)
    {
        if (valatDeal || a == b || Math.Max(a, b) < TargetScore) return -1;
        return a > b ? 0 : 1;
    }

    public DealResult FinishDeal(Deal deal)
    {
        if (deal.Phase != DealPhase.Finished) throw new InvalidOperationException("Deal is not finished");

        var score = Scoring.Score(deal.Contract!, deal.TrickPoints, deal.TricksWon, deal.Declarations, deal.Belots, Hanging);
        Hanging = score.HangingOut;
        Scores[0] += score.GamePoints[0];
        Scores[1] += score.GamePoints[1];
        DealNumber++;

        var result = new DealResult(DealNumber, deal.Seed, deal.Dealer, deal.Contract!, score, Scores.ToArray());
        _history.Add(result);

        Winner = WinnerOf(Scores[0], Scores[1], score.ValatTeam >= 0);

        Dealer = Seats.Next(Dealer);
        return result;
    }
}
