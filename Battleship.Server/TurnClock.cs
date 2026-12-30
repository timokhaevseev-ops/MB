namespace Battleship.Server;

public sealed class TurnClock(LobbyService lobbies, ILogger<TurnClock> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await lobbies.Tick(DateTimeOffset.UtcNow); }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Ошибка отправки обновления таймера");
            }
        }
    }
}
