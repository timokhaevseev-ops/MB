using System.Security.Cryptography;
using Battleship.Contracts;
using Battleship.Game;
using Microsoft.AspNetCore.SignalR;

namespace Battleship.Server;

public sealed class LobbyService(IHubContext<GameHub> hub)
{
    private sealed class Player(string token, string connection)
    {
        public DateTimeOffset? ForfeitAt { get; set; }
        public string Token { get; } = token;
        public string? Connection { get; set; } = connection;
    }

    private sealed class Room(string code)
    {
        public string Code { get; } = code;
        public GameSession Game { get; } = new();
        public List<Player> Players { get; } = [];
        public long Revision { get; set; }
        public DateTimeOffset? EmptySince { get; set; }
    }

    private readonly object gate = new();
    private readonly Dictionary<string, Room> rooms = [];
    private readonly Dictionary<string, (Room Room, int Seat)> connections = [];
    private sealed record Delivery(string Connection, MatchView View);

    private static List<Delivery> Capture(Room room)
    {
        room.Revision++;
        var game = room.Game;
        var result = new List<Delivery>();
        for (int seat = 0; seat < room.Players.Count; seat++)
        {
            if (room.Players[seat].Connection is not string connection) continue;
            int other = 1 - seat;
            result.Add(new(connection, new(room.Code, room.Revision, game.Phase, seat,
                room.Players.Count == 2, room.Players.ElementAtOrDefault(other)?.Connection != null,
                game.Ready(seat), game.Ready(other), game.ActiveSeat, game.Turn, game.Deadline,
                game.Winner, game.Field(seat, true), game.Field(other, false), game.Message)));
        }
        return result;
    }

    private Task Send(List<Delivery> deliveries) => Task.WhenAll(deliveries.Select(d =>
        hub.Clients.Client(d.Connection).SendAsync("State", d.View)));

    public Task Enter(string connection, string? code, string token)
    {
        if (!Guid.TryParseExact(token, "N", out _)) throw new HubException("Некорректный ключ игрока.");
        code = code?.Trim().ToUpperInvariant();
        List<Delivery> deliveries;
        lock (gate)
        {
            Room? room = rooms.Values.FirstOrDefault(r => r.Players.Any(p => p.Token == token));
            if (connections.TryGetValue(connection, out var prior) &&
                prior.Room.Players[prior.Seat].Token != token)
                throw new HubException("Соединение уже занято.");
            if (room != null)
            {
                if (code != null && code != room.Code) throw new HubException("Неверный код комнаты.");
                int seat = room.Players.FindIndex(p => p.Token == token);
                if (room.Players[seat].Connection is string old) connections.Remove(old);
                room.Players[seat].Connection = connection;
                room.Players[seat].ForfeitAt = null;
                connections[connection] = (room, seat);
            }
            else
            {
                if (code == null)
                {
                    do { code = Convert.ToHexString(RandomNumberGenerator.GetBytes(3)); }
                    while (rooms.ContainsKey(code));
                    rooms.Add(code, room = new Room(code));
                }
                else if (!rooms.TryGetValue(code, out room)) throw new HubException("Комната не найдена.");
                if (room.Players.Count == 2) throw new HubException("Комната заполнена.");
                connections[connection] = (room, room.Players.Count);
                room.Players.Add(new Player(token, connection));
            }
            room.EmptySince = null;
            deliveries = Capture(room);
        }
        return Send(deliveries);
    }

    private async Task Change(string connection, Action<GameSession, int, DateTimeOffset> action)
    {
        List<Delivery> deliveries;
        string? error = null;
        lock (gate)
        {
            if (!connections.TryGetValue(connection, out var entry))
                throw new HubException("Сначала войдите в комнату.");
            var now = DateTimeOffset.UtcNow;
            entry.Room.Game.Expire(now);
            try { action(entry.Room.Game, entry.Seat, now); }
            catch (RuleException ex) { error = ex.Message; }
            deliveries = Capture(entry.Room);
        }
        await Send(deliveries);
        if (error != null) throw new HubException(error);
    }

    public Task Place(string connection, FleetPlacementStrategy strategy) =>
        Change(connection, (g, seat, now) => g.PlaceFleet(seat, strategy, now));
    public Task Fire(string connection, int turn, Cell cell) =>
        Change(connection, (g, seat, now) => g.Fire(seat, turn, cell, now));

    public Task Disconnect(string connection, bool voluntary = false)
    {
        List<Delivery> deliveries;
        lock (gate)
        {
            if (!connections.Remove(connection, out var entry)) return Task.CompletedTask;
            var room = entry.Room;
            var player = room.Players[entry.Seat];
            player.Connection = null;
            if (voluntary && room.Players.Count == 1)
            {
                rooms.Remove(room.Code);
                return Task.CompletedTask;
            }
            if (voluntary) room.Game.Forfeit(entry.Seat);
            else player.ForfeitAt = DateTimeOffset.UtcNow.AddSeconds(30);
            if (entry.Room.Players.All(p => p.Connection == null))
                entry.Room.EmptySince = DateTimeOffset.UtcNow;
            deliveries = Capture(entry.Room);
        }
        return Send(deliveries);
    }

    public Task Tick(DateTimeOffset now)
    {
        var deliveries = new List<Delivery>();
        lock (gate)
        {
            foreach (var room in rooms.Values.ToArray())
            {
                if (room.EmptySince?.AddMinutes(10) <= now) rooms.Remove(room.Code);
                else if (room.Players.Count == 2 && room.EmptySince == null &&
                         room.Game.Phase != Phase.Finished &&
                         room.Players.FindIndex(p => p.ForfeitAt <= now) is int absent && absent >= 0)
                {
                    room.Game.Forfeit(absent);
                    deliveries.AddRange(Capture(room));
                }
                else if (room.Game.Expire(now)) deliveries.AddRange(Capture(room));
            }
        }
        return Send(deliveries);
    }
}
