using Battleship.Contracts;

namespace Battleship.Game;

public sealed class RuleException(string message) : Exception(message);

internal sealed class Ship(Cell[] cells)
{
    private readonly HashSet<Cell> hits = [];
    public IReadOnlyList<Cell> Cells => cells;
    public bool Sunk => hits.Count == cells.Length;
    public void Hit(Cell cell) => hits.Add(cell);
}

public sealed class Board
{
    private readonly Dictionary<Cell, Ship> occupied = [];
    private readonly HashSet<Cell> shots = [];
    public bool Defeated => occupied.Count > 0 && occupied.Values.All(ship => ship.Sunk);

    internal static Cell[] CellsOf(Placement p) => Enumerable.Range(0, p.Length)
        .Select(i => new Cell(p.Start.X + (p.Vertical ? 0 : i), p.Start.Y + (p.Vertical ? i : 0))).ToArray();

    internal static bool Inside(Cell c) => c.X >= 0 && c.Y >= 0 && c.X < Rules.Size && c.Y < Rules.Size;

    internal static bool Fits(Cell[] cells, HashSet<Cell> used) =>
        cells.All(c => Inside(c) && !used.Any(other =>
            Math.Abs(other.X - c.X) <= 1 && Math.Abs(other.Y - c.Y) <= 1));

    public static Board FromFleet(IReadOnlyList<Placement> fleet)
    {
        if (fleet.Count != Rules.Fleet.Count || fleet.Any(p => p is null) ||
            !fleet.Select(p => p.Length).OrderDescending().SequenceEqual(Rules.Fleet))
            throw new RuleException("Проверьте состав флота.");

        var board = new Board();
        var used = new HashSet<Cell>();
        foreach (var p in fleet)
        {
            var cells = CellsOf(p);
            if (!Fits(cells, used))
                throw new RuleException("Корабли должны помещаться на поле и не соприкасаться.");
            var ship = new Ship(cells);
            foreach (var c in ship.Cells)
                board.occupied.Add(c, ship);
            used.UnionWith(cells);
        }
        return board;
    }

    public Tile FireAt(Cell cell)
    {
        if (!Inside(cell)) throw new RuleException("Выстрел за пределами поля.");
        if (!shots.Add(cell)) throw new RuleException("В эту клетку уже стреляли.");
        if (!occupied.TryGetValue(cell, out var ship)) return Tile.Miss;
        ship.Hit(cell);
        return ship.Sunk ? Tile.Sunk : Tile.Hit;
    }

    public Tile[] View(bool owner)
    {
        var tiles = new Tile[Rules.Size * Rules.Size];
        foreach (var (cell, ship) in occupied)
            if (owner || shots.Contains(cell))
                tiles[cell.Y * Rules.Size + cell.X] = ship.Sunk ? Tile.Sunk :
                    shots.Contains(cell) ? Tile.Hit : Tile.Ship;
        foreach (var miss in shots.Where(c => !occupied.ContainsKey(c)))
            tiles[miss.Y * Rules.Size + miss.X] = Tile.Miss;
        return tiles;
    }
}
