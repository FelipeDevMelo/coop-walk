using Godot;

namespace CoopWalk.Controls;

public enum InputKind { None, Key, Mouse, Button, Axis }

/// <summary>
/// One physical input an action can be bound to: a keyboard key (by position), a mouse button, a
/// gamepad button or a gamepad trigger.
/// </summary>
public readonly record struct InputCode(InputKind Kind, long Code)
{
    private const float TriggerThreshold = 0.5f;

    /// <summary>An input map event with this device matches every gamepad, not only the first.</summary>
    private const int AnyDevice = -1;

    public static InputCode None => default;
    public static InputCode Of(Key key) => new(InputKind.Key, (long)key);
    public static InputCode Of(MouseButton button) => new(InputKind.Mouse, (long)button);
    public static InputCode Of(JoyButton button) => new(InputKind.Button, (long)button);
    public static InputCode Of(JoyAxis trigger) => new(InputKind.Axis, (long)trigger);

    public InputEvent ToEvent() => Kind switch
    {
        InputKind.Key => new InputEventKey { PhysicalKeycode = (Key)Code },
        InputKind.Mouse => new InputEventMouseButton { ButtonIndex = (MouseButton)Code },
        InputKind.Button => new InputEventJoypadButton { Device = AnyDevice, ButtonIndex = (JoyButton)Code },
        InputKind.Axis => new InputEventJoypadMotion { Device = AnyDevice, Axis = (JoyAxis)Code, AxisValue = 1f },
        _ => null,
    };

    /// <summary>Whether it is down on the keyboard or mouse.</summary>
    public bool IsDown() => Kind switch
    {
        InputKind.Key => Input.IsPhysicalKeyPressed((Key)Code),
        InputKind.Mouse => Input.IsMouseButtonPressed((MouseButton)Code),
        _ => false,
    };

    /// <summary>Whether it is down on one specific gamepad.</summary>
    public bool IsDown(int device) => Kind switch
    {
        InputKind.Button => Input.IsJoyButtonPressed(device, (JoyButton)Code),
        InputKind.Axis => Input.GetJoyAxis(device, (JoyAxis)Code) > TriggerThreshold,
        _ => false,
    };

    /// <summary>The short name shown in hints and menus.</summary>
    public string Name => Kind switch
    {
        InputKind.Key => KeyName((Key)Code),
        InputKind.Mouse => (MouseButton)Code switch
        {
            MouseButton.Left => "LMB",
            MouseButton.Right => "RMB",
            MouseButton.Middle => "MMB",
            _ => $"Mouse {Code}",
        },
        InputKind.Button => (JoyButton)Code switch
        {
            JoyButton.A => "A",
            JoyButton.B => "B",
            JoyButton.X => "X",
            JoyButton.Y => "Y",
            JoyButton.LeftShoulder => "LB",
            JoyButton.RightShoulder => "RB",
            JoyButton.LeftStick => "L3",
            JoyButton.RightStick => "R3",
            JoyButton.DpadUp => Core.Loc.T("D-pad up"),
            JoyButton.DpadDown => Core.Loc.T("D-pad down"),
            JoyButton.DpadLeft => Core.Loc.T("D-pad left"),
            JoyButton.DpadRight => Core.Loc.T("D-pad right"),
            _ => $"Button {Code}",
        },
        InputKind.Axis => (JoyAxis)Code == JoyAxis.TriggerLeft ? "LT" : "RT",
        _ => "-",
    };

    /// <summary>Keys are bound by position, so the name follows the player's keyboard layout.</summary>
    private static string KeyName(Key physical)
    {
        var label = DisplayServer.GetName() == "headless" ? Key.None : DisplayServer.KeyboardGetKeycodeFromPhysical(physical);
        return OS.GetKeycodeString(label == Key.None ? physical : label);
    }

    public override string ToString() => $"{(int)Kind}:{Code}";

    public static InputCode Parse(string text, InputCode fallback)
    {
        var parts = text.Split(':');
        return parts.Length == 2 && int.TryParse(parts[0], out int kind) && long.TryParse(parts[1], out long code)
            ? new InputCode((InputKind)kind, code)
            : fallback;
    }
}
