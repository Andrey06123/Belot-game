using System.Diagnostics;
using Belot.Core;

namespace Belot.AI;

/// <summary>
/// Exact play with all hands open (alpha-beta). Value = card points the given team still
/// takes, current trick and last trick bonus included. A transposition table keyed by the
/// four hands and the leader caches positions at trick boundaries.
/// </summary>
public sealed class DoubleDummySolver
{
    public sealed class TimeUp : Exception { }

    private const int Infinity = 10_000;

    private readonly uint[] _hands = new uint[4];
    private readonly TranspositionTable _table;
    private readonly int[] _points = new int[32];
    private ContractType _ct;
    private int _maxTeam = -1;
    private long _deadline = long.MaxValue;
    private int _leafAt = -1;

    public DoubleDummySolver(int tableBits = 20)
    {
        _table = new TranspositionTable(tableBits);
    }

    public long Nodes { get; private set; }

    /// <summary>Sets the contract and the side we score for. Clears the table if they change.</summary>
    public void Prepare(ContractType ct, int maxTeam)
    {
        if (ct == _ct && maxTeam == _maxTeam) return;
        _ct = ct;
        _maxTeam = maxTeam;
        _table.Clear();

        for (int c = 0; c < 32; c++) _points[c] = Rules.Points(c, ct);
    }

    /// <summary>Forget cached positions (the search horizon may differ between decisions).</summary>
    public void NewDecision() => _table.Clear();

    /// <summary>Value for the prepared team after <paramref name="card"/> is played into <paramref name="trick"/>.</summary>
    public int ValueAfter(uint[] hands, in TrickState trick, int card, long deadlineTimestamp = long.MaxValue, int guess = 40)
    {
        hands.CopyTo(_hands, 0);
        _hands[trick.NextPlayer] &= ~(1u << card);
        _deadline = deadlineTimestamp;
        SetHorizon(trick);
        return Mtd(trick.Play(card, _ct), guess);
    }

    /// <summary>Value of the position itself (the player to move picks optimally).</summary>
    public int Value(uint[] hands, in TrickState trick)
    {
        hands.CopyTo(_hands, 0);
        _deadline = long.MaxValue;
        SetHorizon(trick);
        return Mtd(trick, 40);
    }

    // Exact search is cheap from 5 tricks left. Before that only the next two
    // tricks are searched and the rest is estimated with a greedy playout.
    private void SetHorizon(in TrickState trick)
    {
        int cards = CardSet.Count(_hands[0] | _hands[1] | _hands[2] | _hands[3]) + trick.Count;
        int tricksLeft = (cards + 3) / 4;
        _leafAt = tricksLeft >= 6 ? tricksLeft - 2 : -1;
    }

    // MTD(f): a few zero-window searches are much cheaper than one wide search
    private int Mtd(TrickState t, int guess)
    {
        int lower = -Infinity, upper = Infinity, g = guess;
        while (lower < upper)
        {
            int beta = g == lower ? g + 1 : g;
            g = Search(t, beta - 1, beta);
            if (g < beta) upper = g;
            else lower = g;
        }
        return g;
    }

    private int Search(TrickState t, int alpha, int beta)
    {
        if (t.Count == 4)
        {
            int points = t.Points;
            bool last = (_hands[0] | _hands[1] | _hands[2] | _hands[3]) == 0;
            if (last) points += 10;
            int gain = (t.WinningPlayer & 1) == _maxTeam ? points : 0;
            if (last) return gain;
            return gain + Search(TrickState.Start(t.WinningPlayer), alpha - gain, beta - gain);
        }

        Nodes++;
        if ((Nodes & 0x3FFF) == 0 && Stopwatch.GetTimestamp() > _deadline) throw new TimeUp();

        if (t.Count == 0 && _leafAt > 0 && CardSet.Count(_hands[t.Leader]) <= _leafAt)
            return Playout(t);

        ulong keyA = 0, keyB = 0;
        if (t.Count == 0)
        {
            keyA = _hands[0] | ((ulong)_hands[1] << 32);
            keyB = _hands[2] | ((ulong)_hands[3] << 32);
            if (_table.TryGet(keyA, keyB, t.Leader, out int lower, out int upper))
            {
                if (lower >= beta) return lower;
                if (upper <= alpha) return upper;
                if (lower == upper) return lower;
                if (lower > alpha) alpha = lower;
                if (upper < beta) beta = upper;
            }
        }

        int a0 = alpha, b0 = beta;
        int player = t.NextPlayer;
        uint legal = Rules.LegalMask(_hands[player], t, _ct);
        bool maximize = (player & 1) == _maxTeam;
        int best = maximize ? -Infinity : Infinity;

        Span<int> moves = stackalloc int[8];
        int count = OrderMoves(legal, t, player, moves);
        uint remaining = _hands[0] | _hands[1] | _hands[2] | _hands[3] | t.Cards;
        uint tried = 0;

        for (int i = 0; i < count; i++)
        {
            int c = moves[i];
            if (IsEquivalentToTried(c, tried, remaining)) continue;
            uint bit = 1u << c;
            tried |= bit;

            _hands[player] &= ~bit;
            int v = Search(t.Play(c, _ct), alpha, beta);
            _hands[player] |= bit;

            if (maximize)
            {
                if (v > best) best = v;
                if (best > alpha) alpha = best;
            }
            else
            {
                if (v < best) best = v;
                if (best < beta) beta = best;
            }
            if (alpha >= beta) break;
        }

        if (t.Count == 0)
        {
            int lower = best > a0 ? best : -Infinity;   // fail low: only an upper bound
            int upper = best < b0 ? best : Infinity;    // fail high: only a lower bound
            _table.Store(keyA, keyB, t.Leader, lower, upper);
        }
        return best;
    }

    /// <summary>Rough value of the rest of the deal: every player plays a greedy card.</summary>
    private int Playout(TrickState t)
    {
        Span<uint> h = stackalloc uint[4];
        for (int p = 0; p < 4; p++) h[p] = _hands[p];
        int total = 0;
        while (true)
        {
            if (t.Count == 4)
            {
                int points = t.Points;
                bool last = (h[0] | h[1] | h[2] | h[3]) == 0;
                if (last) points += 10;
                if ((t.WinningPlayer & 1) == _maxTeam) total += points;
                if (last) return total;
                t = TrickState.Start(t.WinningPlayer);
                continue;
            }

            int player = t.NextPlayer;
            int c = GreedyCard(Rules.LegalMask(h[player], t, _ct), t, player);
            h[player] &= ~(1u << c);
            t = t.Play(c, _ct);
        }
    }

    private int GreedyCard(uint legal, in TrickState t, int player)
    {
        int best = -1, bestKey = int.MinValue;
        while (legal != 0)
        {
            int c = System.Numerics.BitOperations.TrailingZeroCount(legal);
            legal &= legal - 1;
            int power = Rules.Power(c, _ct);
            int key;
            if (t.Count == 0)
                key = power * 4 - (Rules.IsTrumpCard(c, _ct) ? 3 : 0);
            else if (Seats.SameTeam(player, t.WinningPlayer))
                key = Rules.Beats(c, t.WinningCard, _ct) ? -power : 100 + _points[c] * 4 + power;
            else if (Rules.Beats(c, t.WinningCard, _ct))
                key = 200 - power * 4 - (Rules.IsTrumpCard(c, _ct) ? 2 : 0);
            else
                key = -_points[c] * 4 - power;
            if (key > bestKey)
            {
                bestKey = key;
                best = c;
            }
        }
        return best;
    }

    /// <summary>
    /// Two cards of one suit with nothing left between them and the same points
    /// play exactly the same, so only one of them needs searching.
    /// </summary>
    private bool IsEquivalentToTried(int c, uint tried, uint remaining)
    {
        uint same = tried & CardSet.SuitMask(c >> 3);
        while (same != 0)
        {
            int d = System.Numerics.BitOperations.TrailingZeroCount(same);
            same &= same - 1;
            if (_points[d] != _points[c]) continue;
            int low = Rules.Power(c, _ct) < Rules.Power(d, _ct) ? c : d;
            int high = low == c ? d : c;
            uint between = Rules.HigherInSuit(low, _ct) & ~Rules.HigherInSuit(high, _ct) & ~(1u << high);
            if ((between & remaining) == 0) return true;
        }
        return false;
    }

    /// <summary>Likely best moves first: cheap winners, points to a winning partner, low discards.</summary>
    private int OrderMoves(uint legal, in TrickState t, int player, Span<int> moves)
    {
        Span<int> keys = stackalloc int[8];
        int n = 0;
        while (legal != 0)
        {
            int c = System.Numerics.BitOperations.TrailingZeroCount(legal);
            legal &= legal - 1;
            int power = Rules.Power(c, _ct);
            bool trump = Rules.IsTrumpCard(c, _ct);
            int key;
            if (t.Count == 0)
            {
                key = power * 4 + (trump ? 2 : 0) + _points[c] / 4;
            }
            else
            {
                bool beats = Rules.Beats(c, t.WinningCard, _ct);
                if (Seats.SameTeam(player, t.WinningPlayer))
                    key = beats ? 500 - power : 1000 + _points[c] * 4 + power;
                else
                    key = beats ? 1000 - power * 4 - (trump ? 2 : 0) : 500 - _points[c] * 4 - power;
            }

            int j = n++;
            while (j > 0 && keys[j - 1] < key)
            {
                keys[j] = keys[j - 1];
                moves[j] = moves[j - 1];
                j--;
            }
            keys[j] = key;
            moves[j] = c;
        }
        return n;
    }

    private sealed class TranspositionTable
    {
        private struct Entry
        {
            public ulong A, B;
            public int Generation;
            public short Lower, Upper;
            public byte Leader;
        }

        private readonly Entry[] _entries;
        private readonly int _mask;
        private int _generation = 1;

        public TranspositionTable(int bits)
        {
            _entries = new Entry[1 << bits];
            _mask = (1 << bits) - 1;
        }

        public void Clear() => _generation++;

        private int Index(ulong a, ulong b, int leader)
        {
            ulong h = a * 0x9E3779B97F4A7C15UL ^ (b + (ulong)leader) * 0xC2B2AE3D27D4EB4FUL;
            h ^= h >> 31;
            return (int)(h & (ulong)_mask);
        }

        public bool TryGet(ulong a, ulong b, int leader, out int lower, out int upper)
        {
            ref var e = ref _entries[Index(a, b, leader)];
            if (e.Generation == _generation && e.A == a && e.B == b && e.Leader == leader)
            {
                lower = e.Lower;
                upper = e.Upper;
                return true;
            }
            lower = upper = 0;
            return false;
        }

        public void Store(ulong a, ulong b, int leader, int lower, int upper)
        {
            ref var e = ref _entries[Index(a, b, leader)];
            if (e.Generation == _generation && e.A == a && e.B == b && e.Leader == leader)
            {
                lower = Math.Max(lower, e.Lower);
                upper = Math.Min(upper, e.Upper);
            }
            e.A = a;
            e.B = b;
            e.Leader = (byte)leader;
            e.Generation = _generation;
            e.Lower = (short)Math.Max(lower, -Infinity);
            e.Upper = (short)Math.Min(upper, Infinity);
        }
    }
}
