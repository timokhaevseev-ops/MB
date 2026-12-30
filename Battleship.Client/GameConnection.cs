using Battleship.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

namespace Battleship.Client;

internal sealed class GameConnection(Uri server, string? initialCode) : IAsyncDisposable
{
    private readonly HubConnection hub = new HubConnectionBuilder()
        .WithUrl(new Uri(server, "/game")).WithAutomaticReconnect().Build();
    private readonly string token = Guid.NewGuid().ToString("N");
    private string? code = initialCode;
    public event Action<MatchView>? Updated;
    public event Action<string, bool>? ConnectionChanged;
    public bool Closed => hub.State == HubConnectionState.Disconnected;

    public void Subscribe()
    {
        hub.On<MatchView>("State", state => { code = state.Room; Updated?.Invoke(state); });
        hub.Reconnecting += _ => Notify("Связь потеряна. Идёт переподключение…");
        hub.Closed += _ => Notify("Связь закрыта. Нажмите «Переподключиться».");
        hub.Reconnected += async _ =>
        {
            try { await Enter(); }
            catch (Exception ex) { await Notify(ex.Message); }
        };
    }

    private Task Notify(string message)
    {
        ConnectionChanged?.Invoke(message, false);
        return Task.CompletedTask;
    }

    private async Task Enter()
    {
        await hub.InvokeAsync("Enter", code, token);
        ConnectionChanged?.Invoke("Соединение установлено.", true);
    }

    public async Task Connect()
    {
        if (Closed) await hub.StartAsync();
        await Enter();
    }

    public Task<Placement[]> Auto() => hub.InvokeAsync<Placement[]>("AutoPlace");
    public Task Leave() => hub.InvokeAsync("Leave");
    public Task Place(Placement[] fleet) => hub.InvokeAsync("ManualPlace", fleet);
    public Task Fire(int turn, Cell cell) => hub.InvokeAsync("Fire", turn, cell);
    public ValueTask DisposeAsync() => hub.DisposeAsync();
}
