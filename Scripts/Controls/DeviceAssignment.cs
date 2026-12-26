using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Controls;

// Which device each split-screen player uses. Plain rules with no engine calls: the connected
// gamepads are passed in, so they can be checked without real hardware (see DeviceTest).

/// <summary>A device a split-screen player can use: the keyboard + mouse, one gamepad, or nothing.</summary>
public readonly record struct InputDevice
{
    private const int NoneCode = -2;
    private const int KeyboardCode = -1;

    private readonly int _code;

    private InputDevice(int code) => _code = code;

    public static InputDevice None => new(NoneCode);
    public static InputDevice Keyboard => new(KeyboardCode);
    public static InputDevice Gamepad(int device) => new(device);

    public bool IsNone => _code == NoneCode;
    public bool IsKeyboard => _code == KeyboardCode;
    public bool IsGamepad => _code >= 0;
    /// <summary>The engine's joypad id; only meaningful when <see cref="IsGamepad"/>.</summary>
    public int Pad => _code;

    public string Name => IsNone ? Core.Loc.T("No device") : IsKeyboard ? Core.Loc.T("Keyboard + mouse") : Core.Loc.T("Gamepad {0}", _code + 1);

    public PlayerInput CreateInput() =>
        IsNone ? new NoInput() : IsKeyboard ? new KeyboardMouseInput() : new JoypadInput(_code);

    /// <summary>Whether it can be used now, given the connected gamepads.</summary>
    public bool IsAvailable(IReadOnlyList<int> pads) => !IsGamepad || pads.Contains(_code);
}

/// <summary>
/// The choice made before a split-screen game starts. With no choice made, every player gets a
/// gamepad if there are enough, otherwise player 1 gets keyboard + mouse and the rest get the pads.
/// </summary>
public sealed class DevicePlan
{
    private readonly Dictionary<int, InputDevice> _picks = new();

    /// <summary>The device each player would get right now. No device is given twice.</summary>
    public InputDevice[] Resolve(int players, IReadOnlyList<int> pads)
    {
        var result = new InputDevice?[players];
        var taken = new HashSet<InputDevice>();
        for (int i = 0; i < players; i++)
            if (_picks.TryGetValue(i, out var pick) && pick.IsAvailable(pads) && (pick.IsNone || taken.Add(pick)))
                result[i] = pick;

        // The players with no (usable) choice share what is left
        var free = new Queue<InputDevice>(pads.Select(InputDevice.Gamepad).Where(d => !taken.Contains(d)));
        bool keyboard = !taken.Contains(InputDevice.Keyboard) && free.Count < result.Count(d => d == null);
        for (int i = 0; i < players; i++)
        {
            if (result[i] != null) continue;
            result[i] = keyboard ? InputDevice.Keyboard : free.Count > 0 ? free.Dequeue() : InputDevice.None;
            keyboard = false;
        }
        return result.Select(d => d.Value).ToArray();
    }

    /// <summary>
    /// Moves one player to the next (step 1) or previous (step -1) device. Taking another player's
    /// device swaps the two; the other players keep what they had.
    /// </summary>
    public void Cycle(int player, int step, int players, IReadOnlyList<int> pads)
    {
        var now = Resolve(players, pads);
        var options = new List<InputDevice> { InputDevice.Keyboard };
        options.AddRange(pads.Select(InputDevice.Gamepad));
        options.Add(InputDevice.None);
        var next = options[(options.IndexOf(now[player]) + step + options.Count) % options.Count];

        for (int i = 0; i < players; i++)
            if (!now[i].IsNone) _picks[i] = now[i];

        int other = next.IsNone ? -1 : System.Array.IndexOf(now, next);
        _picks[player] = next;
        if (other < 0 || other == player) return;
        // A player left with nothing is not pinned to it: a gamepad plugged in later is theirs
        if (now[player].IsNone) _picks.Remove(other);
        else _picks[other] = now[player];
    }
}

/// <summary>
/// The devices during a split-screen game, with unplugging and plugging back in. Players with no
/// device wait; those who lost a gamepad are served before those who never had one.
/// <see cref="Disconnect"/>, <see cref="Connect"/> and <see cref="Claim"/> return the index of the
/// player whose device changed, or -1.
/// </summary>
public sealed class DeviceSeats
{
    private readonly List<InputDevice> _devices;
    private readonly List<InputDevice?> _lost;

    public DeviceSeats(IEnumerable<InputDevice> devices)
    {
        _devices = devices.ToList();
        _lost = _devices.Select(_ => (InputDevice?)null).ToList();
    }

    public int Players => _devices.Count;

    public void Insert(int player, InputDevice device)
    {
        _devices.Insert(player, device);
        _lost.Insert(player, null);
    }

    public void RemoveAt(int player)
    {
        _devices.RemoveAt(player);
        _lost.RemoveAt(player);
    }

    public InputDevice this[int player] => _devices[player];

    /// <summary>This player's gamepad was unplugged and they have no replacement yet.</summary>
    public bool Lost(int player) => _lost[player] != null;

    public bool InUse(InputDevice device) => !device.IsNone && _devices.Contains(device);
    public bool AnyoneWaiting => _devices.Any(d => d.IsNone);

    public int Disconnect(int pad)
    {
        int player = _devices.IndexOf(InputDevice.Gamepad(pad));
        if (player < 0) return -1;
        _lost[player] = _devices[player];
        _devices[player] = InputDevice.None;
        return player;
    }

    /// <summary>A gamepad was plugged in: it goes straight to a player who lost theirs.</summary>
    public int Connect(int pad)
    {
        var device = InputDevice.Gamepad(pad);
        return InUse(device) ? -1 : Give(LostPlayerFor(device), device);
    }

    /// <summary>A button was pressed on an unused device: any waiting player may take it.</summary>
    public int Claim(InputDevice device)
    {
        if (device.IsNone || InUse(device)) return -1;
        int player = LostPlayerFor(device);
        return Give(player >= 0 ? player : _devices.FindIndex(d => d.IsNone), device);
    }

    // The player whose own gamepad is coming back, otherwise the first one who lost any
    private int LostPlayerFor(InputDevice device)
    {
        int owner = _lost.IndexOf(device);
        return owner >= 0 ? owner : _lost.FindIndex(d => d != null);
    }

    private int Give(int player, InputDevice device)
    {
        if (player < 0) return -1;
        _devices[player] = device;
        _lost[player] = null;
        return player;
    }
}
