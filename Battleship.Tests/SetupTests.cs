using Battleship.Client;
using Battleship.Contracts;
using Battleship.Game;
using Xunit;

namespace Battleship.Tests;

public class SetupTests
{
    [Fact]
    public void CanMoveLongShipAfterAutoPlacement()
    {
        var draft = new FleetDraft();
        draft.Ships.AddRange(new RandomPlacementStrategy().GetPlacements());
        var ship = draft.Ships[0];
        Assert.True(draft.PickUp(FleetDraft.Cells(ship).Last()));
        Assert.False(draft.Complete);
        Assert.Equal(4, draft.NextLength);
        Assert.False(draft.TryAdd(draft.Ships[0].Start));
        Assert.True(draft.TryAdd(ship.Start));
        Assert.True(draft.Complete);
        Board.FromFleet(draft.Ships);
    }

    [Fact]
    public void LeavingDuringSetupEndsGameOnce()
    {
        var game = new GameSession();
        game.Forfeit(0);
        game.Forfeit(1);
        Assert.Equal(1, game.Winner);
        Assert.Equal(Phase.Finished, game.Phase);
        Assert.Throws<RuleException>(() => game.PlaceFleet(1, new RandomPlacementStrategy(), DateTimeOffset.UtcNow));
    }
}
