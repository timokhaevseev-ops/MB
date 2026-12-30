using Battleship.Contracts;

namespace Battleship.Client;

internal sealed class FleetDraft
{
    public List<Placement> Ships { get; } = [];
    public bool Vertical { get; set; }
    public bool Complete => Ships.Count == Rules.Fleet.Count;

    public static IEnumerable<Cell> Cells(Placement p) => Enumerable.Range(0, p.Length)
        .Select(i => new Cell(p.Start.X + (p.Vertical ? 0 : i), p.Start.Y + (p.Vertical ? i : 0)));

    public int NextLength => Rules.Fleet.First(length =>
        Ships.Count(p => p.Length == length) < Rules.Fleet.Count(n => n == length));

    public bool PickUp(Cell cell)
    {
        var ship = Ships.FirstOrDefault(p => Cells(p).Contains(cell));
        if (ship == null) return false;
        Vertical = ship.Vertical;
        return Ships.Remove(ship);
    }

    public bool TryAdd(Cell start)
    {
        if (Complete) return false;
        var ship = new Placement(start, NextLength, Vertical);
        var occupied = Ships.SelectMany(Cells).ToArray();
        if (Cells(ship).Any(c => c.X >= Rules.Size || c.Y >= Rules.Size ||
            occupied.Any(p => Math.Abs(p.X - c.X) <= 1 && Math.Abs(p.Y - c.Y) <= 1))) return false;
        Ships.Add(ship);
        return true;
    }
}
