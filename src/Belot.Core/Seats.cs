namespace Belot.Core;

/// <summary>
/// Seats go counter-clockwise: South (human) -> East -> North -> West,
/// so the next player is always (p + 1) % 4. Teams: South/North = 0, East/West = 1.
/// </summary>
public static class Seats
{
    public const int South = 0, East = 1, North = 2, West = 3;

    private static readonly string[] Names = { "South", "East", "North", "West" };

    public static string Name(int seat) => Names[seat & 3];
    public static int Next(int seat) => (seat + 1) & 3;
    public static int Partner(int seat) => (seat + 2) & 3;
    public static int Team(int seat) => seat & 1;
    public static bool SameTeam(int a, int b) => ((a ^ b) & 1) == 0;
}
