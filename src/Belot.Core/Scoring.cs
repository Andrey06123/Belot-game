namespace Belot.Core;

public sealed record DealScore(int[] Raw, int[] GamePoints, int HangingOut, int ValatTeam, string Outcome);

public static class Scoring
{
    /// <summary>Last digit from which points round up: 6 suit, 4 All trumps, 5 No trumps.</summary>
    public static int RoundDigit(ContractType ct) => ct switch
    {
        ContractType.AllTrumps => 4,
        ContractType.NoTrumps => 5,
        _ => 6
    };

    public static int ToGamePoints(int raw, ContractType ct) =>
        raw / 10 + (raw % 10 >= RoundDigit(ct) ? 1 : 0);

    /// <summary>
    /// Both teams at once. If both end exactly on the rounding digit only the lower one
    /// rounds up (on equal points the <paramref name="preferTeam"/> one does).
    /// </summary>
    public static (int A, int B) ToGamePoints(int a, int b, ContractType ct, int preferTeam = 0)
    {
        int ga = ToGamePoints(a, ct), gb = ToGamePoints(b, ct);
        int d = RoundDigit(ct);
        if (a % 10 == d && b % 10 == d)
        {
            bool aRoundsUp = a < b || (a == b && preferTeam == 0);
            if (aRoundsUp) gb = b / 10;
            else ga = a / 10;
        }
        return (ga, gb);
    }

    /// <param name="trickPoints">card points + last trick per team, as counted in the deal</param>
    /// <param name="hangingIn">game points left hanging from earlier deals</param>
    public static DealScore Score(Contract contract, int[] trickPoints, int[] tricksWon,
        IEnumerable<Declaration> declarations, IEnumerable<Declaration> belots, int hangingIn)
    {
        var ct = contract.Type;
        int factor = ct == ContractType.NoTrumps ? 2 : 1;
        var raw = new int[2];
        for (int t = 0; t < 2; t++) raw[t] = trickPoints[t] * factor;

        int valat = tricksWon[0] == 8 ? 0 : tricksWon[1] == 8 ? 1 : -1;
        if (valat >= 0) raw[valat] += 90;

        var decl = Declarations.Score(declarations, ct);
        raw[0] += decl[0];
        raw[1] += decl[1];
        if (ct != ContractType.NoTrumps)
            foreach (var b in belots) raw[b.Team] += b.Points;

        int bid = contract.Team, def = 1 - bid;
        var game = new int[2];
        int hangingOut = 0;
        string outcome;

        if (contract.Multiplier > 1)
        {
            int winner = raw[bid] > raw[def] ? bid : def;
            game[winner] = ToGamePoints(raw[0] + raw[1], ct) * contract.Multiplier + hangingIn;
            outcome = winner == bid ? "Made, doubled" : "Down, doubled";
        }
        else if (raw[bid] > raw[def])
        {
            var (a, b) = ToGamePoints(raw[0], raw[1], ct, def);
            game[0] = a;
            game[1] = b;
            game[bid] += hangingIn;
            outcome = "Made";
        }
        else if (raw[bid] < raw[def])
        {
            game[def] = ToGamePoints(raw[0] + raw[1], ct) + hangingIn;
            outcome = "Down";
        }
        else
        {
            var (a, b) = ToGamePoints(raw[0], raw[1], ct, def);
            var g = new[] { a, b };
            game[def] = g[def];
            hangingOut = hangingIn + g[bid];
            outcome = "Hanging";
        }

        if (valat >= 0) outcome += ", valat";
        return new DealScore(raw, game, hangingOut, valat, outcome);
    }
}
