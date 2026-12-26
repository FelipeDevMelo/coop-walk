using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Core;

/// <summary>
/// Friends joining and leaving at this machine while a game runs, online or not. A gamepad plugged in
/// is offered a place (Start on it accepts), and the pause menu's page can add a player at any time.
/// Joining takes a bot's fairy: the host decides, and only then does the screen split. It never splits
/// just because a gamepad was plugged in, since many players only change what they play with.
/// Before the game, friends come in through the lobby (<see cref="LobbyPlayers"/>).
/// </summary>
public partial class CouchPlayers : Node
{
    private const double OfferSeconds = 12;
    // One controller can show up as two devices: its second press of Start must not pause the game
    private const double QuietSeconds = 0.5;

    public Game Game { get; set; }

    /// <summary>The pause menu's page is open and waits for a press on the device that will join.</summary>
    public bool Adding { get; set; }

    private readonly Dictionary<int, InputDevice> _pending = new(); // by seat: asked the host for a fairy
    private readonly HashSet<int> _offered = new();
    private double _offerLeft;
    private double _quiet;
    private InputDevice _first = InputDevice.Keyboard; // what the player alone here last played with
    private int _planned;

    private LocalPlayers Locals => Game.Locals;

    /// <summary>What the first player holds, or would keep if a friend joined now.</summary>
    public InputDevice FirstDevice => Locals.IsSplit ? Locals.Slots[0].Device
        : Game.LobbyPlayers.IsOpen && Game.LobbyPlayers.Count > 0 ? Game.LobbyPlayers.FirstDevice
        : _first.IsAvailable(Locals.Hotplug.UsablePads()) ? _first : InputDevice.Keyboard;

    /// <summary>In a game, with a fairy left for one more player.</summary>
    public bool HasRoom => !Game.Menu.IsOpen && Locals.Primary.Target != null && Game.Lobby.Room > _pending.Count;

    // Always: the pause menu's page works while the tree is paused
    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    // ---------------------------------------------------------------- joining

    /// <summary>Client: this many players sit here; the friends ask for fairies once the first player has one.</summary>
    public void Plan(int players) => _planned = players;

    /// <summary>Seats everyone at once, with the devices of the menu's plan. The first player is already in.</summary>
    public void Seat(int players)
    {
        _planned = 0;
        if (players < 2) return;
        var devices = Locals.DevicePlan.Resolve(players, Locals.Hotplug.UsablePads());
        _first = devices[0];
        for (int seat = 1; seat < players; seat++)
            Ask(seat, devices[seat], ((int)Game.Menu.ChosenFairy + seat) % FairyCatalog.Count);
    }

    /// <summary>A gamepad nobody uses was plugged in: tell the players how to join with it.</summary>
    public void Offer(int pad)
    {
        if (!HasRoom || InUse(InputDevice.Gamepad(pad)) || Locals.Hotplug.AnyoneWaiting) return;
        _offered.Add(pad);
        _offerLeft = OfferSeconds;
        GD.Print($"Offered a place to {InputDevice.Gamepad(pad).Name}");
    }

    /// <summary>A friend leaves; their fairy becomes a bot.</summary>
    public void Leave(int seat)
    {
        if (seat <= 0 || Locals.Slots.All(s => s.Seat != seat)) return;
        GD.Print($"Player {seat + 1} leaves this screen");
        _first = Locals.Slots[0].Device;
        Locals.Remove(seat);
        Game.Roster.LeaveSeat(seat);
    }

    /// <summary>Every peer, when a fairy changes hands and before the roles are worked out.</summary>
    public void OnFairyGiven(long player)
    {
        if (player == 0 || PlayerId.PeerOf(player) != Game.LocalPeer) return;
        int seat = PlayerId.SeatOf(player);
        if (_pending.Remove(seat, out var device) || (seat > 0 && Game.LobbyPlayers.TryDevice(seat, out device)))
        {
            GD.Print($"Player {seat + 1} joins this screen: {device.Name}");
            Locals.Add(seat, device, FirstDevice);
        }
        else if (seat == 0 && _planned > 1)
        {
            int players = _planned;
            _planned = 0;
            Callable.From(() => Seat(players)).CallDeferred();
        }
    }

    /// <summary>The host had no fairy left for this seat.</summary>
    public void OnRefused(int seat)
    {
        if (_pending.Remove(seat)) Game.Menu.ShowBanner("The game is full: every fairy has a player.");
    }

    private void Ask(int seat, InputDevice device, int fairy)
    {
        _pending[seat] = device;
        Game.Roster.AskForFairy(seat, fairy);
    }

    private void Join(InputDevice device)
    {
        int seat = Enumerable.Range(1, Game.MaxPlayers - 1).First(s => !_pending.ContainsKey(s) && Locals.Slots.All(l => l.Seat != s));
        _offered.Clear();
        _quiet = QuietSeconds;
        if (Game.Pause.IsOpen) Game.Pause.Resume();
        Ask(seat, device, -1);
    }

    private bool InUse(InputDevice device) =>
        _pending.ContainsValue(device) || (Locals.IsSplit ? Locals.Slots.Any(s => s.Device == device) : FirstDevice == device);

    // ---------------------------------------------------------------- the offer and its answer

    public override void _Process(double delta)
    {
        _quiet -= delta;
        if (_offered.Count > 0)
        {
            _offered.RemoveWhere(pad => !Locals.Hotplug.UsablePads().Contains(pad)); // unplugged again
            if (!PlayerInput.Suspended) _offerLeft -= delta;
            if (_offerLeft <= 0 || !HasRoom) _offered.Clear();
        }
        string offer = _offered.Count > 0 ? Loc.T("Gamepad connected.\nPress Start on it to play together on this screen.") : "";
        foreach (var slot in Locals.Slots) slot.Rig.JoinOffer = offer;
    }

    // Before the pause menu and the focused button, which would also take the press
    public override void _Input(InputEvent @event)
    {
        if (Game.LobbyPlayers.IsOpen) return; // it has its own way in
        var device = DeviceOf(@event);
        if (device.IsNone) return;
        bool start = @event is InputEventJoypadButton { ButtonIndex: JoyButton.Start };
        bool enter = Adding && @event is InputEventKey { PhysicalKeycode: Key.Enter or Key.KpEnter };

        if ((start || enter) && Answer(device))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        // Alone, every device plays: remember which one, to keep it if a friend joins
        if (!Locals.IsSplit && !(device.IsGamepad && _offered.Contains(device.Pad))) _first = device;
    }

    /// <summary>Start (or Enter) on a device: true when it meant joining.</summary>
    private bool Answer(InputDevice device)
    {
        if (device.IsGamepad && _quiet > 0) return true;
        // A player with no device comes first: any button on it makes it theirs (see DeviceHotplug)
        if (!HasRoom || InUse(device) || Locals.Hotplug.AnyoneWaiting) return false;
        if (device.IsGamepad && !Locals.Hotplug.UsablePads().Contains(device.Pad)) return false;
        if (Adding || (!PlayerInput.Suspended && _offered.Contains(device.Pad)))
        {
            Join(device);
            return true;
        }
        // Split already, so this gamepad is nobody's: offer again instead of pausing everyone
        if (!Locals.IsSplit || PlayerInput.Suspended) return false;
        Offer(device.Pad);
        return _offered.Contains(device.Pad);
    }

    private static InputDevice DeviceOf(InputEvent @event) => @event switch
    {
        InputEventJoypadButton { Pressed: true } button => InputDevice.Gamepad(button.Device),
        InputEventJoypadMotion { AxisValue: > 0.5f or < -0.5f } motion => InputDevice.Gamepad(motion.Device),
        InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true } => InputDevice.Keyboard,
        _ => InputDevice.None,
    };
}
