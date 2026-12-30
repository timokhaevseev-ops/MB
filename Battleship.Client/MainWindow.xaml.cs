using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Battleship.Contracts;

namespace Battleship.Client;

public partial class MainWindow : Window
{
    private readonly FleetDraft draft = new();
    private readonly Button[] home = new Button[100], target = new Button[100];
    private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private GameConnection? connection;
    private MatchView? state;
    private bool online, busy;

    public MainWindow()
    {
        InitializeComponent();
        BuildField(HomeGrid, home, Home_Click);
        BuildField(TargetGrid, target, Target_Click);
        clock.Tick += (_, _) => ShowTime();
        clock.Start();
        Closing += async (_, e) =>
        {
            if (connection == null) return;
            e.Cancel = true;
            clock.Stop();
            IsEnabled = false;
            await Task.Yield();
            await Reset();
            Close();
        };
        Render();
    }

    private static void BuildField(Panel grid, Button[] buttons, RoutedEventHandler click)
    {
        for (int y = -1; y < Rules.Size; y++)
        for (int x = -1; x < Rules.Size; x++)
        {
            if (x < 0 || y < 0)
            {
                string label = y >= 0 ? (y + 1).ToString() : x >= 0 ? ((char)('А' + x)).ToString() : "";
                grid.Children.Add(new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center });
                continue;
            }
            var button = new Button { Tag = new Cell(x, y), Width = 30, Height = 30,
                Margin = new Thickness(1), Padding = new Thickness(0), BorderThickness = new Thickness(0),
                FontWeight = FontWeights.Bold, Focusable = true };
            button.Click += click;
            grid.Children.Add(button);
            buttons[y * Rules.Size + x] = button;
        }
    }

    private async Task Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        Render();
        try { await action(); }
        catch (Exception ex) { Status.Text = "Ошибка: " + ex.GetBaseException().Message; }
        finally { busy = false; Render(); }
    }

    private async Task Open(string? code)
    {
        if (!Uri.TryCreate(Address.Text.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != "http" && uri.Scheme != "https"))
            throw new ArgumentException("Введите адрес сервера с http:// или https://.");
        if (code != null && code.Length != 6) throw new ArgumentException("Введите шестизначный код комнаты.");
        var client = new GameConnection(uri, code);
        connection = client;
        client.Subscribe();
        client.Updated += snapshot => Dispatcher.InvokeAsync(() =>
        {
            if (connection != client || snapshot.Revision <= (state?.Revision ?? 0)) return;
            state = snapshot;
            Code.Text = snapshot.Room;
            Render();
        });
        client.ConnectionChanged += (message, connected) => Dispatcher.InvokeAsync(() =>
        {
            if (connection != client) return;
            online = connected;
            Status.Text = message;
            Render();
        });
        await client.Connect();
    }

    private async Task Reset()
    {
        var old = connection;
        connection = null;
        state = null;
        online = false;
        draft.Ships.Clear();
        if (old != null)
        {
            try { await old.Leave().WaitAsync(TimeSpan.FromSeconds(2)); }
            catch (Exception) { /* При потере связи сервер применит таймер выхода. */ }
            finally { await old.DisposeAsync(); }
        }
        Status.Text = "";
    }

    private bool CanPlace => online && !busy && state is { Phase: Phase.Setup, Ready: false };
    private bool CanShoot => online && !busy && state is { Phase: Phase.Battle } && state.ActiveSeat == state.Seat;

    private void Render()
    {
        Address.IsEnabled = Code.IsEnabled = Create.IsEnabled = Join.IsEnabled = connection == null && !busy;
        Leave.IsEnabled = connection != null && !busy;
        Retry.IsEnabled = connection != null && !online && !busy;
        Setup.Visibility = state is { Phase: Phase.Setup, Ready: false } ? Visibility.Visible : Visibility.Collapsed;
        Setup.IsEnabled = CanPlace;
        Rotate.Content = draft.Vertical ? "Ориентация ↓" : "Ориентация →";
        Undo.IsEnabled = draft.Ships.Count > 0;
        Submit.IsEnabled = draft.Complete;
        MatchStatus.Text = state switch {
            null => "Создайте комнату или войдите по коду",
            { Phase: Phase.Finished } => state.Winner == state.Seat ? "Вы победили!" : "Победил соперник",
            { Phase: Phase.Battle } => state.ActiveSeat == state.Seat ? "Ваш ход" : "Ход соперника",
            { HasOpponent: false } => $"Комната {state.Room} · передайте код сопернику",
            { Ready: true } => "Ваш флот готов · ожидаем соперника",
            _ => $"Комната {state.Room} · расстановка"
        };
        if (state is { HasOpponent: true, OpponentOnline: false }) MatchStatus.Text += " · соперник вне сети";
        Hint.Text = state is { Phase: Phase.Setup, Ready: false } ?
            (draft.Complete ? "Нажмите на корабль, чтобы переставить его, или подтвердите флот." :
            $"Выберите на своём поле начало корабля длиной {draft.NextLength} или нажмите авторасстановку.") :
            state?.Message ?? "";
        var own = state?.Own.ToArray() ?? new Tile[100];
        if (state is { Ready: false })
            foreach (var cell in draft.Ships.SelectMany(FleetDraft.Cells)) own[cell.Y * Rules.Size + cell.X] = Tile.Ship;
        for (int i = 0; i < 100; i++)
        {
            Paint(home[i], own[i], CanPlace);
            var tile = state?.Enemy[i] ?? Tile.Water;
            Paint(target[i], tile, CanShoot && tile == Tile.Water);
        }
        ShowTime();
    }

    private static void Paint(Button b, Tile tile, bool interactive)
    {
        (b.Content, b.Background) = tile switch {
            Tile.Ship => ("■", Brushes.LightSteelBlue), Tile.Miss => ("•", Brushes.LightGray),
            Tile.Hit => ("×", Brushes.SandyBrown), Tile.Sunk => ("✕", Brushes.LightCoral),
            _ => ("", Brushes.PowderBlue)
        };
        b.IsHitTestVisible = b.Focusable = interactive;
    }

    private void ShowTime() => Clock.Text = state?.Deadline is DateTimeOffset end ?
        $"{Math.Clamp((int)Math.Ceiling((end - DateTimeOffset.UtcNow).TotalSeconds), 0, Rules.SecondsPerTurn)} с" : "";

    private async void Create_Click(object s, RoutedEventArgs e) => await Run(() => Open(null));
    private async void Join_Click(object s, RoutedEventArgs e) => await Run(() => Open(Code.Text.Trim()));
    private async void Retry_Click(object s, RoutedEventArgs e) => await Run(() => connection!.Connect());
    private async void Leave_Click(object s, RoutedEventArgs e) => await Run(Reset);
    private async void Auto_Click(object s, RoutedEventArgs e) => await Run(async () =>
    {
        var client = connection!;
        var fleet = await client.Auto();
        if (client != connection || state?.Phase != Phase.Setup) return;
        draft.Ships.Clear();
        draft.Ships.AddRange(fleet);
        Status.Text = "";
    });
    private async void Submit_Click(object s, RoutedEventArgs e) => await Run(() => connection!.Place(draft.Ships.ToArray()));
    private void Rotate_Click(object s, RoutedEventArgs e) { draft.Vertical = !draft.Vertical; Render(); }
    private void Undo_Click(object s, RoutedEventArgs e) { draft.Ships.RemoveAt(draft.Ships.Count - 1); Render(); }
    private void Home_Click(object s, RoutedEventArgs e)
    {
        if (!CanPlace) return;
        var cell = (Cell)((Button)s).Tag;
        Status.Text = (draft.Complete ? draft.PickUp(cell) : draft.TryAdd(cell)) ? "" : "Корабль здесь разместить нельзя.";
        Render();
    }
    private async void Target_Click(object s, RoutedEventArgs e)
    {
        if (CanShoot) await Run(() => connection!.Fire(state!.Turn, (Cell)((Button)s).Tag));
    }
}
