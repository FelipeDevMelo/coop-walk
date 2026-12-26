using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CoopWalk.Core;

/// <summary>
/// This machine's side of the <see cref="Lobby"/>: the screen, the players sitting here with their devices, and
/// what they press. A player alone uses every device; Start on a gamepad nobody uses brings a friend in. The
/// screen closes when the host has given everyone here a fairy.
/// </summary>
public partial class LobbyPlayers : Node
{
    // One controller can show up as two devices: its second press of Start must not pause the game
    private const double QuietSeconds = 0.5;
    private const float StickPress = 0.5f, StickRelease = 0.3f;

    private enum Press { None, Left, Right, Confirm, Cancel, Start }

    private sealed class Here
    {
        public int Seat;
        public InputDevice Device;
    }

    public Game Game { get; set; }

    public bool IsOpen => _view != null;

    /// <summary>How many players sit here, while the lobby is open.</summary>
    public int Count => _here.Count;

    /// <summary>What the first player holds, or last used while alone.</summary>
    public InputDevice FirstDevice => _here[0].Device;

    private readonly List<Here> _here = new();
    private readonly HashSet<int> _tilted = new(); // gamepads whose stick has not come back since its last step
    private LobbyView _view;
    private double _quiet;

    private bool Alone => _here.Count == 1;
    private IReadOnlyList<int> Pads => Game.Locals.Hotplug.UsablePads();

    // ---------------------------------------------------------------- opening and closing

    /// <summary>The level is loaded: these many players here choose their fairies.</summary>
    public void Open(int players)
    {
        var devices = players > 1 ? Game.Locals.DevicePlan.Resolve(players, Pads) : new[] { Game.Couch.FirstDevice };
        _view = new LobbyView { Name = "Screen" };
        AddChild(_view);
        GetViewport().Disable3D = true; // the world waits unseen
        Game.Menu.HideBanner();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GD.Print($"Lobby opened for {players} here");
        for (int seat = 0; seat < players; seat++)
        {
            _here.Add(new Here { Seat = seat, Device = devices[seat] });
            Game.Lobby.AskSeat(seat);
        }
        Refresh();
    }

    public override void _ExitTree() => GetViewport().Disable3D = false; // the window outlives the scene

    /// <summary>Every peer, after any change in the lobby.</summary>
    public void OnSeatsChanged()
    {
        if (!IsOpen)
        {
            // A friend who asked for a seat in the very moment the others here got their fairies: too late for this screen
            foreach (var seat in Game.Lobby.Seats.Where(s => PlayerId.PeerOf(s.Player) == Game.LocalPeer && PlayerId.SeatOf(s.Player) > 0).ToList())
                Game.Lobby.AskLeave(PlayerId.SeatOf(seat.Player));
            return;
        }
        if (Game.Locals.Primary.Target != null && _here.All(h => SeatOf(h) == null)) Close();
    }

    private void Close()
    {
        GD.Print("Lobby closed: everyone here has a fairy");
        _view.QueueFree();
        _view = null;
        _here.Clear();
        GetViewport().Disable3D = false;
        Game.CaptureMouse();
        Game.Levels.Announce();
    }

    /// <summary>A seat's device, for the view that opens when its fairy is given.</summary>
    public bool TryDevice(int seat, out InputDevice device)
    {
        var here = _here.Find(h => h.Seat == seat);
        device = here?.Device ?? InputDevice.None;
        return here != null;
    }

    /// <summary>The host had no place left for a friend here.</summary>
    public void OnRefused(int seat)
    {
        _here.RemoveAll(h => h.Seat == seat);
        Game.Menu.ShowBanner("The game is full: every fairy has a player.");
    }

    // ---------------------------------------------------------------- friends at this screen

    private void Join(InputDevice device)
    {
        if (_quiet > 0) return;
        if (Game.Lobby.Room <= 0)
        {
            Game.Menu.ShowBanner("The game is full: every fairy has a player.");
            return;
        }
        _quiet = QuietSeconds;
        int seat = Enumerable.Range(1, Game.MaxPlayers - 1).First(s => _here.All(h => h.Seat != s));
        GD.Print($"Lobby: {device.Name} joins as player {seat + 1} here");
        _here.Add(new Here { Seat = seat, Device = device });
        Game.Lobby.AskSeat(seat);
    }

    private void Leave(Here here)
    {
        _here.Remove(here);
        Game.Lobby.AskLeave(here.Seat);
    }

    // ---------------------------------------------------------------- input

    // Before the pause menu, which would also take Esc and Start
    public override void _Input(InputEvent @event)
    {
        if (!IsOpen || Game.Pause.IsOpen || Game.ReportForm.IsOpen) return;
        if (@event is InputEventMouse mouse)
        {
            OnMouse(mouse);
            return;
        }
        var (device, press) = Read(@event);
        if (press == Press.None || !Handle(device, press)) return;
        GetViewport().SetInputAsHandled();
    }

    /// <summary>True when the press was meant for the lobby.</summary>
    private bool Handle(InputDevice device, Press press)
    {
        bool usable = !device.IsGamepad || Pads.Contains(device.Pad);
        if (Alone)
        {
            var first = _here[0];
            if (press == Press.Start && device != first.Device && usable)
            {
                Join(device);
                return true;
            }
            if (press == Press.Start) return _quiet > 0;
            first.Device = device; // the last one used is theirs if a friend joins
            return Act(first, press);
        }
        var here = _here.Find(h => h.Device == device);
        if (here != null) return press == Press.Start ? _quiet > 0 : Act(here, press);

        // Nobody's device: a player without one takes it, otherwise it brings a friend
        if (!usable || press is not (Press.Start or Press.Confirm)) return device.IsGamepad;
        var waiting = _here.Find(h => h.Device.IsNone);
        if (waiting != null) waiting.Device = device;
        else if (press == Press.Start || device.IsKeyboard) Join(device);
        return true;
    }

    private bool Act(Here here, Press press)
    {
        if (SeatOf(here) is not { } seat) return press != Press.Cancel; // the host has not answered yet
        switch (press)
        {
            case Press.Left or Press.Right:
                int step = press == Press.Left ? -1 : 1;
                if (!seat.Ready) Game.Lobby.AskLook(here.Seat, (FairyType)Mathf.PosMod((int)seat.Fairy + step, FairyCatalog.Count));
                return true;
            case Press.Confirm:
                if (!seat.Ready) Game.Lobby.AskChoose(here.Seat, true);
                else if (here.Seat == 0) StopWaiting();
                return true;
            case Press.Cancel when seat.Ready:
                Game.Lobby.AskChoose(here.Seat, false);
                return true;
            case Press.Cancel when here.Seat > 0:
                Leave(here);
                return true;
            case Press.Cancel:
                Game.Pause.Open();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Confirming once more: go on without friends who have no device, or (host) who have not come yet.</summary>
    private void StopWaiting()
    {
        foreach (var here in _here.Where(h => h.Device.IsNone).ToList()) Leave(here);
        Game.Lobby.StartAnyway();
    }

    // The mouse belongs to whoever has the keyboard
    private void OnMouse(InputEventMouse mouse)
    {
        var here = Alone ? _here[0] : _here.Find(h => h.Device.IsKeyboard);
        if (here == null || SeatOf(here) is not { } seat || _view.FairyAt(mouse.Position) is not { } fairy) return;
        if (mouse is InputEventMouseMotion { Relative: var moved } && moved != Vector2.Zero)
        {
            if (!seat.Ready && seat.Fairy != fairy) Game.Lobby.AskLook(here.Seat, fairy);
        }
        else if (mouse is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            if (Alone) here.Device = InputDevice.Keyboard;
            if (seat.Ready && seat.Fairy != fairy) return;
            if (!seat.Ready) Game.Lobby.AskLook(here.Seat, fairy);
            Game.Lobby.AskChoose(here.Seat, !seat.Ready);
        }
    }

    private (InputDevice, Press) Read(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventKey { Pressed: true, Echo: false } key:
                return (InputDevice.Keyboard, key.PhysicalKeycode switch
                {
                    Key.Left or Key.A => Press.Left,
                    Key.Right or Key.D => Press.Right,
                    Key.Enter or Key.KpEnter or Key.Space => Press.Confirm,
                    Key.Escape or Key.Backspace => Press.Cancel,
                    _ => Press.None,
                });
            case InputEventJoypadButton { Pressed: true } button:
                return (InputDevice.Gamepad(button.Device), button.ButtonIndex switch
                {
                    JoyButton.DpadLeft => Press.Left,
                    JoyButton.DpadRight => Press.Right,
                    JoyButton.A => Press.Confirm,
                    JoyButton.B => Press.Cancel,
                    JoyButton.Start => Press.Start,
                    _ => Press.None,
                });
            case InputEventJoypadMotion { Axis: JoyAxis.LeftX } stick:
                // A stick sends a stream of values: one step per tilt
                if (Mathf.Abs(stick.AxisValue) < StickRelease) _tilted.Remove(stick.Device);
                else if (Mathf.Abs(stick.AxisValue) >= StickPress && _tilted.Add(stick.Device))
                    return (InputDevice.Gamepad(stick.Device), stick.AxisValue < 0 ? Press.Left : Press.Right);
                break;
        }
        return (InputDevice.None, Press.None);
    }

    // ---------------------------------------------------------------- the screen

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        _quiet -= delta;
        // Unplugged: the player waits for a device, as in the game
        foreach (var here in _here)
            if (!Alone && here.Device.IsGamepad && !Pads.Contains(here.Device.Pad)) here.Device = InputDevice.None;
        Refresh();
        _view.Stage.Advance((float)delta);
    }

    private void Refresh() => _view.Show(Everyone(), Game.Lobby.Countdown > 0 ? Game.Lobby.Countdown : null, Help(), Side());

    /// <summary>Those already playing, then those choosing.</summary>
    private List<LobbyPlayer> Everyone()
    {
        var players = Game.Roster.All.Where(f => !f.IsBot).Select(f => (Id: f.Controller, f.Fairy, Ready: true))
            .Concat(Game.Lobby.Seats.Select(s => (Id: s.Player, s.Fairy, s.Ready)));
        return players.Take(Game.MaxPlayers).Select((p, i) =>
            new LobbyPlayer(i + 1, Game.Names.Display(p.Id), p.Fairy, p.Ready, PlayerId.PeerOf(p.Id) == Game.LocalPeer)).ToList();
    }

    private string Help()
    {
        if (_here.Find(h => h.Device.IsNone) is { } waiting)
            return Loc.T("Player {0}: press a button on a gamepad to join", waiting.Seat + 1)
                + (SeatOf(_here[0]) is { Ready: true } ? "    " + Loc.T("Enter / A: go without them") : "");
        if (_here.Count == 0 || _here.Any(h => SeatOf(h) is not { Ready: true })) return Loc.T("Left / Right: look    Enter / A: choose    Esc / B: back");
        return Game.IsServer && Game.Lobby.EveryoneReady
            ? Loc.T("Waiting for friends    Enter / A: start without them    Esc / B: back")
            : Loc.T("Waiting for the others    Esc / B: back");
    }

    private string Side()
    {
        int here = Game.MaxPlayers - Game.Lobby.Room;
        string text = Loc.T("{0} of {1} players", here, Game.MaxPlayers);
        if (Game.Lobby.Room <= 0) return text;
        if (SteamService.InLobby) text += "\n" + Loc.T("F2: invite friends");
        return text + "\n" + Loc.T("Start on a gamepad: join here");
    }

    private LobbySeat? SeatOf(Here here) => Game.Lobby.Find(PlayerId.Of(Game.LocalPeer, here.Seat));
}
