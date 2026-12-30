using Battleship.Contracts;
using Battleship.Game;
using Xunit;

namespace Battleship.Tests;

public sealed class GameTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;
    private static readonly Placement[] Fleet = [
        new(new(0,0),4,false), new(new(0,2),3,false), new(new(0,4),3,false),
        new(new(0,6),2,false), new(new(0,8),2,false), new(new(5,0),2,false),
        new(new(5,2),1,false), new(new(5,4),1,false), new(new(5,6),1,false), new(new(5,8),1,false)
    ];

    private static GameSession Battle()
    {
        var game = new GameSession();
        for (int seat = 0; seat < 2; seat++)
            game.PlaceFleet(seat, new ManualPlacementStrategy(Fleet), Start);
        return game;
    }

    [Fact]
    public void AutoPlacementProducesValidHiddenFleet()
    {
        for (int i = 0; i < 40; i++)
        {
            var board = Board.FromFleet(new RandomPlacementStrategy().GetPlacements());
            Assert.Equal(20, board.View(true).Count(t => t == Tile.Ship));
            Assert.All(board.View(false), tile => Assert.Equal(Tile.Water, tile));
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    [InlineData(10, 9)]
    public void InvalidFleetCanBeCorrected(int x, int y)
    {
        var game = new GameSession();
        var broken = Fleet.ToArray();
        broken[^1] = new(new(x,y),1,false);
        Assert.Throws<RuleException>(() => game.PlaceFleet(0, new ManualPlacementStrategy(broken), Start));
        Assert.False(game.Ready(0));
        game.PlaceFleet(0, new ManualPlacementStrategy(Fleet), Start);
        Assert.True(game.Ready(0));
    }

    [Fact]
    public void DeadlineRejectsLateShotAndTransfersTurnOnce()
    {
        var game = Battle();
        int turn = game.Turn;
        Assert.False(game.Expire(Start.AddSeconds(29)));
        Assert.Throws<RuleException>(() => game.Fire(0, turn, new(9,9), Start.AddSeconds(30)));
        Assert.False(game.Expire(Start.AddSeconds(30)));
        Assert.Equal(1, game.ActiveSeat);
        Assert.Equal(turn + 1, game.Turn);
        Assert.Equal(Tile.Water, game.Field(1,false)[99]);
    }

    [Fact]
    public void HitKeepsTurnAndDuplicateCannotChangeBoard()
    {
        var game = Battle();
        game.Fire(0, game.Turn, new(0,0), Start);
        Assert.Equal(0, game.ActiveSeat);
        Assert.Equal(Tile.Hit, game.Field(1,false)[0]);
        int turn = game.Turn;
        Assert.Throws<RuleException>(() => game.Fire(0, turn, new(0,0), Start));
        Assert.Equal(turn, game.Turn);
        game.Fire(0, turn, new(9,9), Start);
        Assert.Equal(1, game.ActiveSeat);
    }

    [Fact]
    public void SinkingLastShipFinishesGame()
    {
        var game = Battle();
        foreach (var ship in Fleet)
        for (int i = 0; i < ship.Length; i++)
            game.Fire(0, game.Turn, new(ship.Start.X + i,ship.Start.Y), Start);
        Assert.Equal(Phase.Finished, game.Phase);
        Assert.Equal(0, game.Winner);
        Assert.Null(game.Deadline);
        Assert.Throws<RuleException>(() => game.Fire(0, game.Turn, new(9,9), Start));
    }
}
