using Battleship.Contracts;
using Battleship.Game;
using Microsoft.AspNetCore.SignalR;

namespace Battleship.Server;

public sealed class GameHub(LobbyService lobbies) : Hub
{
    public Task Enter(string? code, string token) =>
        lobbies.Enter(Context.ConnectionId, code, token);
    public IReadOnlyList<Placement> AutoPlace() => new RandomPlacementStrategy().GetPlacements();
    public Task Leave() => lobbies.Disconnect(Context.ConnectionId, true);
    public Task ManualPlace(Placement[] fleet) =>
        lobbies.Place(Context.ConnectionId, new ManualPlacementStrategy(fleet ?? []));
    public Task Fire(int turn, Cell cell) => lobbies.Fire(Context.ConnectionId, turn, cell);
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await lobbies.Disconnect(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
