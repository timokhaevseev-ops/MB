using Battleship.Contracts;

namespace Battleship.Game;

public abstract class FleetPlacementStrategy
{
    public abstract IReadOnlyList<Placement> GetPlacements();
}

public sealed class ManualPlacementStrategy(IReadOnlyList<Placement> fleet) : FleetPlacementStrategy
{
    public override IReadOnlyList<Placement> GetPlacements() => fleet;
}

public sealed class RandomPlacementStrategy : FleetPlacementStrategy
{
    public override IReadOnlyList<Placement> GetPlacements()
    {
        var fleet = new List<Placement>();
        var used = new HashSet<Cell>();
        bool PlaceNext()
        {
            if (fleet.Count == Rules.Fleet.Count) return true;
            int length = Rules.Fleet[fleet.Count];
            var candidates = (from y in Enumerable.Range(0, Rules.Size)
                              from x in Enumerable.Range(0, Rules.Size)
                              from v in length == 1 ? new[] { false } : new[] { false, true }
                              select new Placement(new Cell(x, y), length, v)).ToArray();
            Random.Shared.Shuffle(candidates);
            foreach (var candidate in candidates)
            {
                var cells = Board.CellsOf(candidate);
                if (!Board.Fits(cells, used)) continue;
                fleet.Add(candidate);
                used.UnionWith(cells);
                if (PlaceNext()) return true;
                used.ExceptWith(cells);
                fleet.RemoveAt(fleet.Count - 1);
            }
            return false;
        }

        if (!PlaceNext()) throw new RuleException("Не удалось расставить флот.");
        return fleet;
    }
}
