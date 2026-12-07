using Godot;
using System;
using System.Collections.Generic;

namespace CoopWalk.Core;

/// <summary>
/// Split-screen devices while playing. An unplugged gamepad's player is told in their view; a
/// gamepad plugged in goes to them, and any waiting player can press a button on an unused device.
/// Which player gets what is decided by <see cref="DeviceSeats"/>.
/// It pauses with the game, so pressing buttons in the pause menu claims nothing.
/// </summary>
public partial class DeviceHotplug : Node
{
    // One controller can show up as several devices, some of them dead, arriving one at a time:
    // wait before choosing, or a dead entry seen alone would pass the InputSetup.Gamepads filter
    private const double SettleSeconds = 0.5;

    public LocalPlayers Locals { get; set; }

    /// <summary>The gamepads that can be handed out. Only tests replace it, to fake hardware.</summary>
    public Func<List<int>> UsablePads { get; set; } = InputSetup.Gamepads;

    private DeviceSeats _seats;
    private readonly List<int> _arrived = new();
    private double _settle;

    public override void _Ready() => Input.Singleton.JoyConnectionChanged += OnJoyConnectionChanged;

    public override void _ExitTree() => Input.Singleton.JoyConnectionChanged -= OnJoyConnectionChanged;

    /// <summary>Starts from these devices, one per local player.</summary>
    public void Seat(IReadOnlyList<InputDevice> devices)
    {
        _seats = new DeviceSeats(devices);
        _arrived.Clear();
        Apply();
    }

    public void OnJoyConnectionChanged(long device, bool connected)
    {
        int pad = (int)device;
        _arrived.Remove(pad);
        if (connected)
        {
            _arrived.Add(pad);
            _settle = SettleSeconds;
            return;
        }
        int player = _seats.Disconnect(pad);
        if (player < 0) return;
        GD.Print($"P{player + 1} lost {InputDevice.Gamepad(pad).Name}");
        Apply();
    }

    public override void _Process(double delta)
    {
        if (_arrived.Count == 0 || (_settle -= delta) > 0) return;
        var usable = UsablePads();
        foreach (int pad in _arrived)
            if (usable.Contains(pad)) Announce(_seats.Connect(pad));
        _arrived.Clear();
    }

    public override void _Input(InputEvent @event)
    {
        if (PlayerInput.Suspended || !_seats.AnyoneWaiting) return;
        var device = @event switch
        {
            InputEventJoypadButton { Pressed: true } button when UsablePads().Contains(button.Device) =>
                InputDevice.Gamepad(button.Device),
            InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Space or Key.Enter } => InputDevice.Keyboard,
            _ => InputDevice.None,
        };
        int player = _seats.Claim(device);
        if (player < 0) return;
        Announce(player);
        GetViewport().SetInputAsHandled(); // the press that joins must not also pause or click
    }

    private void Announce(int player)
    {
        if (player < 0) return;
        GD.Print($"P{player + 1} now uses {_seats[player].Name}");
        Apply();
    }

    private void Apply()
    {
        for (int i = 0; i < _seats.Players; i++) Locals.SetDevice(i, _seats[i], Notice(i));
    }

    private string Notice(int player)
    {
        if (!_seats[player].IsNone) return "";
        string keyboard = _seats.InUse(InputDevice.Keyboard) ? "" : Loc.T(" (or Space on the keyboard)");
        return _seats.Lost(player)
            ? Loc.T("Gamepad disconnected.\nPlug it back in, or press a button on an unused gamepad{0}.", keyboard)
            : Loc.T("No device.\nPress a button on an unused gamepad{0} to join.", keyboard);
    }
}
