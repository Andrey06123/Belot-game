using System.Diagnostics;
using Belot.Core;

namespace Belot.AI;

/// <param name="Samples">max sampled deals per card decision</param>
/// <param name="TimeLimitMs">0 = no time limit (repeatable, used by the arena)</param>
/// <param name="BidSamples">sampled deals per bidding decision</param>
public sealed record MonteCarloSettings(int Samples, int TimeLimitMs, int BidSamples, int TableBits = 20)
{
    public static readonly MonteCarloSettings Medium = new(30, 400, 60, 18);
    public static readonly MonteCarloSettings Hard = new(250, 1000, 160, 20);
}

public sealed record MoveAnalysis(Card Best, IReadOnlyDictionary<Card, double> Values, int Samples);

public sealed record BidAnalysis(Bid Best, IReadOnlyList<(Bid Bid, double Value)> Values, int Samples);

/// <summary>
/// Card play: deal the unseen cards many times in ways that fit everything this player
/// knows, solve each deal with all cards open and take the card with the best average
/// point difference. Bidding: simulate deals for every possible bid.
/// </summary>
public sealed class MonteCarloBot : IBot
{
    private readonly MonteCarloSettings _settings;
    private readonly DoubleDummySolver _solver;
    private Random _rng = new(0);

    public MonteCarloBot(string name, MonteCarloSettings settings)
    {
        Name = name;
        _settings = settings;
        _solver = new DoubleDummySolver(settings.TableBits);
    }

    public string Name { get; }

    public void Reset(int seed) => _rng = new Random(seed);

    public Bid ChooseBid(PlayerView view, CancellationToken token) => AnalyzeBid(view, token).Best;

    public Card ChooseCard(PlayerView view, CancellationToken token) => Analyze(view, token).Best;

    public BidAnalysis AnalyzeBid(PlayerView view, CancellationToken token) =>
        BidSimulator.Evaluate(view, _settings.BidSamples, _rng, token);

    public MoveAnalysis Analyze(PlayerView view, CancellationToken token)
    {
        var contract = view.Contract ?? throw new InvalidOperationException("No contract yet");
        var ct = contract.Type;
        var moves = CardSet.Indices(view.LegalCards).ToArray();
        if (moves.Length == 1)
            return new MoveAnalysis(Card.FromIndex(moves[0]), new Dictionary<Card, double> { [Card.FromIndex(moves[0])] = 0 }, 0);

        var knowledge = Knowledge.From(view);
        _solver.Prepare(ct, view.Team);
        _solver.NewDecision();

        int remaining = 10 + view.Trick.Points;
        foreach (int c in CardSet.Indices(~view.PlayedCards)) remaining += Rules.Points(c, ct);
        int factor = ct == ContractType.NoTrumps ? 2 : 1;

        long deadline = _settings.TimeLimitMs > 0
            ? Stopwatch.GetTimestamp() + _settings.TimeLimitMs * Stopwatch.Frequency / 1000
            : long.MaxValue;

        var sums = new double[moves.Length];
        var values = new int[moves.Length];
        var hands = new uint[4];
        int samples = 0, guess = remaining / 2;

        while (samples < _settings.Samples && !token.IsCancellationRequested)
        {
            if (samples > 0 && Stopwatch.GetTimestamp() > deadline) break;
            DealSampler.TrySample(knowledge, _rng, hands);
            try
            {
                for (int i = 0; i < moves.Length; i++)
                {
                    values[i] = _solver.ValueAfter(hands, view.Trick, moves[i], samples == 0 ? long.MaxValue : deadline, guess);
                    guess = values[i];
                }
            }
            catch (DoubleDummySolver.TimeUp)
            {
                break;
            }

            for (int i = 0; i < moves.Length; i++)
                sums[i] += (2 * values[i] - remaining) * factor;
            samples++;
        }

        if (samples == 0)
        {
            int fallback = HeuristicPlay.ChooseCard(view.Hand, view.LegalCards, view.Trick, ct, view.Seat, view.PlayedCards, contract.Team);
            return new MoveAnalysis(Card.FromIndex(fallback), new Dictionary<Card, double>(), 0);
        }

        int best = 0;
        for (int i = 1; i < moves.Length; i++)
            if (sums[i] > sums[best]) best = i;

        var result = new Dictionary<Card, double>();
        for (int i = 0; i < moves.Length; i++) result[Card.FromIndex(moves[i])] = sums[i] / samples;
        return new MoveAnalysis(Card.FromIndex(moves[best]), result, samples);
    }
}
