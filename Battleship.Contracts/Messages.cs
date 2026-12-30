namespace Battleship.Contracts;

public readonly record struct Cell(int X, int Y);
public sealed record Placement(Cell Start, int Length, bool Vertical);
public enum Tile { Water, Ship, Miss, Hit, Sunk }
public enum Phase { Setup, Battle, Finished }

public sealed record MatchView(string Room, long Revision, Phase Phase, int Seat,
    bool HasOpponent, bool OpponentOnline, bool Ready, bool OpponentReady,
    int ActiveSeat, int Turn, DateTimeOffset? Deadline, int? Winner,
    Tile[] Own, Tile[] Enemy, string Message);

public static class Rules
{
    public const int Size = 10;
    public const int SecondsPerTurn = 30;
    public static IReadOnlyList<int> Fleet { get; } =
        Array.AsReadOnly(new[] { 4, 3, 3, 2, 2, 2, 1, 1, 1, 1 });
}
