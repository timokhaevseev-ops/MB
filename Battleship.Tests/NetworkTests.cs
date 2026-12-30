using System.Threading.Channels;
using Battleship.Contracts;
using Battleship.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Battleship.Tests;

public sealed class NetworkTests
{
    private sealed class Peer : IAsyncDisposable
    {
        private readonly Channel<MatchView> states = Channel.CreateUnbounded<MatchView>();
        public HubConnection Hub { get; }
        public Peer(string url)
        {
            Hub = new HubConnectionBuilder().WithUrl(url + "/game").Build();
            Hub.On<MatchView>("State", state => { states.Writer.TryWrite(state); });
        }
        public async Task<MatchView> Read(Func<MatchView,bool> predicate)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            await foreach (var state in states.Reader.ReadAllAsync(timeout.Token))
                if (predicate(state)) return state;
            throw new InvalidOperationException();
        }
        public ValueTask DisposeAsync() => Hub.DisposeAsync();
    }

    [Fact]
    public async Task TwoPlayersConnectShootAndResume()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders().AddConsole();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<LobbyService>();
        builder.Services.AddHostedService<TurnClock>();
        await using var app = builder.Build();
        app.MapHub<GameHub>("/game");
        await app.StartAsync();
        await using var host = new Peer(app.Urls.Single());
        await using var guest = new Peer(app.Urls.Single());
        await using var third = new Peer(app.Urls.Single());
        await Task.WhenAll(host.Hub.StartAsync(), guest.Hub.StartAsync(), third.Hub.StartAsync());
        string guestKey = Guid.NewGuid().ToString("N");
        await host.Hub.InvokeAsync("Enter", (string?)null, Guid.NewGuid().ToString("N"));
        var lobby = await host.Read(_ => true);
        await guest.Hub.InvokeAsync("Enter", lobby.Room, guestKey);
        await Assert.ThrowsAsync<HubException>(() => third.Hub.InvokeAsync("Enter", lobby.Room, Guid.NewGuid().ToString("N")));
        var fleet = await host.Hub.InvokeAsync<Placement[]>("AutoPlace");
        var enemy = await guest.Hub.InvokeAsync<Placement[]>("AutoPlace");
        await guest.Hub.InvokeAsync("ManualPlace", (object)enemy);
        var setup = await host.Read(s => s.OpponentReady);
        Assert.False(setup.Ready);
        Assert.Equal(Phase.Setup, setup.Phase);
        await host.Hub.InvokeAsync("ManualPlace", (object)fleet);
        var start = await host.Read(s => s.Phase == Phase.Battle);
        var other = await guest.Read(s => s.Phase == Phase.Battle);
        Assert.All(start.Enemy, t => Assert.Equal(Tile.Water,t));
        int miss = Array.IndexOf(other.Own, Tile.Water);
        var cell = new Cell(miss % Rules.Size, miss / Rules.Size);
        await host.Hub.InvokeAsync("Fire", start.Turn, cell);
        await guest.Read(s => s.ActiveSeat == 1 && s.Own[miss] == Tile.Miss);
        await guest.Hub.StopAsync();
        await host.Read(s => !s.OpponentOnline);
        await guest.Hub.StartAsync();
        await guest.Hub.InvokeAsync("Enter", lobby.Room, guestKey);
        var resumed = await guest.Read(s => s.Own[miss] == Tile.Miss);
        Assert.Equal(1, resumed.Seat);
        Assert.Equal(other.Own.Count(t => t == Tile.Ship), resumed.Own.Count(t => t == Tile.Ship));
        await host.Read(s => s.OpponentOnline);
        await guest.Hub.InvokeAsync("Leave");
        var final = await host.Read(s => s.Phase == Phase.Finished);
        Assert.Equal(final.Seat, final.Winner);
        Assert.Null(final.Deadline);
    }
}
