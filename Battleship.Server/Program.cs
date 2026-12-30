using Battleship.Server;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddConsole();
builder.Services.AddSignalR();
builder.Services.AddSingleton<LobbyService>();
builder.Services.AddHostedService<TurnClock>();
var app = builder.Build();
app.MapHub<GameHub>("/game");
app.Run();
