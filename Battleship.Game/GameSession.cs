using Battleship.Contracts;

namespace Battleship.Game;

public sealed class GameSession
{
    private readonly Board?[] boards = new Board?[2];
    public Phase Phase { get; private set; } = Phase.Setup;
    public int ActiveSeat { get; private set; }
    public int Turn { get; private set; }
    public DateTimeOffset? Deadline { get; private set; }
    public int? Winner { get; private set; }
    public string Message { get; private set; } = "Расставьте корабли.";
    public bool Ready(int seat) => boards[seat] != null;
    public Tile[] Field(int seat, bool own) => boards[seat]?.View(own) ?? new Tile[Rules.Size * Rules.Size];

    public void Forfeit(int seat)
    {
        if (Phase == Phase.Finished) return;
        Winner = 1 - seat;
        Phase = Phase.Finished;
        Deadline = null;
        Message = "Игрок покинул комнату. Победа присуждена оставшемуся игроку.";
    }

    public void PlaceFleet(int seat, FleetPlacementStrategy strategy, DateTimeOffset now)
    {
        if (Phase != Phase.Setup || Ready(seat)) throw new RuleException("Флот уже принят.");
        boards[seat] = Board.FromFleet(strategy.GetPlacements());
        if (!Ready(0) || !Ready(1)) return;
        Phase = Phase.Battle;
        Message = "Оба флота готовы. Начинает создатель комнаты.";
        StartTurn(0, now);
    }

    private void StartTurn(int seat, DateTimeOffset now)
    {
        ActiveSeat = seat;
        Turn++;
        Deadline = now.AddSeconds(Rules.SecondsPerTurn);
    }

    public bool Expire(DateTimeOffset now)
    {
        if (Phase != Phase.Battle || now < Deadline) return false;
        Message = "Время истекло. Ход передан сопернику.";
        StartTurn(1 - ActiveSeat, now);
        return true;
    }

    public void Fire(int seat, int turn, Cell cell, DateTimeOffset now)
    {
        Expire(now);
        if (Phase != Phase.Battle || ActiveSeat != seat || turn != Turn)
            throw new RuleException("Ход уже завершён или принадлежит сопернику.");
        var target = boards[1 - seat]!;
        var result = target.FireAt(cell);
        string coordinate = $"{(char)('А' + cell.X)}{cell.Y + 1}";
        Message = result switch {
            Tile.Hit => $"{coordinate} — попадание!", Tile.Sunk => $"{coordinate} — потоплен!",
            _ => $"{coordinate} — мимо."
        };
        if (target.Defeated)
        {
            Winner = seat;
            Phase = Phase.Finished;
            Deadline = null;
        }
        else StartTurn(result == Tile.Miss ? 1 - seat : seat, now);
    }
}
