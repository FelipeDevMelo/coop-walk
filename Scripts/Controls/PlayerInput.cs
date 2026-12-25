using Godot;
using System;

namespace CoopWalk.Controls;

/// <summary>Gameplay actions a local player can trigger.</summary>
public enum GameAction
{
    Jump, Magic, Grab, Swap, SwapCycle, BotToggle, BotsFollowAll, BotsWaitAll, Throw, Help,
}

/// <summary>
/// One local player's controls. Online and single-player use <see cref="ActionInput"/> (every
/// device drives the one local fairy); split-screen gives each player their own device.
/// Button presses are latched for one frame so physics code can still see them.
/// </summary>
public abstract class PlayerInput
{
    private static readonly int ActionCount = Enum.GetValues<GameAction>().Length;
    private readonly bool[] _held = new bool[ActionCount];
    private readonly ulong[] _pressedFrame = new ulong[ActionCount];
    private readonly ulong[] _pressedPhysics = new ulong[ActionCount];
    private readonly bool[] _pending = new bool[ActionCount];

    /// <summary>
    /// While a menu covers the game (pause menu online), every local player reads as idle: no
    /// movement, no camera, no buttons. Static because it applies to every device at this machine.
    /// </summary>
    public static bool Suspended { get; set; }

    /// <summary>Shown in the HUD, e.g. "Keyboard + mouse" or "Gamepad 2".</summary>
    public abstract string DeviceName { get; }

    /// <summary>Whether mouse motion turns this player's camera.</summary>
    public abstract bool UsesMouse { get; }

    /// <summary>Whether hints should name gamepad buttons for this player.</summary>
    public virtual bool OnGamepad => !UsesMouse;

    /// <summary>Movement stick or keys: x right, y back, length up to 1.</summary>
    public Vector2 Move() => Suspended ? Vector2.Zero : ReadMove();

    /// <summary>Camera stick: x right, y down, length up to 1 (mouse is handled separately).</summary>
    public Vector2 Look() => Suspended ? Vector2.Zero : ReadLook();

    protected abstract Vector2 ReadMove();
    protected abstract Vector2 ReadLook();

    protected abstract bool RawHeld(GameAction action);

    /// <summary>Call once per process frame, before anything reads presses.</summary>
    public void Update()
    {
        ulong frame = Engine.GetProcessFrames();
        for (int i = 0; i < ActionCount; i++)
        {
            bool held = !Suspended && RawHeld((GameAction)i);
            if (held && !_held[i])
            {
                _pending[i] = true;
                _pressedFrame[i] = frame;
                _pressedPhysics[i] = Engine.GetPhysicsFrames();
            }
            _held[i] = held;
        }
    }

    /// <summary>
    /// For a device handed over mid-game: buttons already down (the one pressed to join) count as
    /// held, not as new presses.
    /// </summary>
    public void Prime()
    {
        for (int i = 0; i < ActionCount; i++) _held[i] = !Suspended && RawHeld((GameAction)i);
    }

    public bool Held(GameAction action) => _held[(int)action];

    /// <summary>
    /// True once per press (the first caller takes it). A press stays valid for a process frame or until
    /// the next physics step, whichever is longer: above 60 fps several frames pass between steps.
    /// </summary>
    public bool Consume(GameAction action)
    {
        int i = (int)action;
        if (!_pending[i]) return false;
        _pending[i] = false;
        return Engine.GetProcessFrames() - _pressedFrame[i] <= 1 || Engine.GetPhysicsFrames() - _pressedPhysics[i] <= 1;
    }
}

/// <summary>The input map name of each gameplay action.</summary>
internal static class ActionNames
{
    private static readonly string[] Names =
    {
        InputSetup.Jump, InputSetup.Magic, InputSetup.Grab, InputSetup.Swap, InputSetup.SwapCycle,
        InputSetup.BotToggle, InputSetup.BotsFollowAll, InputSetup.BotsWaitAll, InputSetup.Throw, InputSetup.Help,
    };

    public static string Of(GameAction action) => Names[(int)action];
}

/// <summary>Uses the input map: keyboard, mouse and any gamepad all drive the same player.</summary>
public sealed class ActionInput : PlayerInput
{
    public override string DeviceName => "Keyboard, mouse or gamepad";
    public override bool UsesMouse => true;

    /// <summary>The last device touched was a gamepad. Set by LocalPlayers.</summary>
    public static bool LastWasGamepad { get; set; }
    public override bool OnGamepad => LastWasGamepad;

    protected override Vector2 ReadMove() =>
        Input.GetVector(InputSetup.MoveLeft, InputSetup.MoveRight, InputSetup.MoveForward, InputSetup.MoveBack);

    protected override Vector2 ReadLook() =>
        Input.GetVector(InputSetup.CamLeft, InputSetup.CamRight, InputSetup.CamUp, InputSetup.CamDown);

    protected override bool RawHeld(GameAction action) => Input.IsActionPressed(ActionNames.Of(action));
}

/// <summary>Keyboard and mouse only (split-screen player using the PC controls).</summary>
public sealed class KeyboardMouseInput : PlayerInput
{
    public override string DeviceName => "Keyboard + mouse";
    public override bool UsesMouse => true;

    protected override Vector2 ReadMove()
    {
        var v = new Vector2(
            Axis(InputSetup.MoveRight) - Axis(InputSetup.MoveLeft),
            Axis(InputSetup.MoveBack) - Axis(InputSetup.MoveForward));
        return v.LimitLength(1f);
    }

    protected override Vector2 ReadLook() => Vector2.Zero;

    protected override bool RawHeld(GameAction action) => Bindings.KeyOf(ActionNames.Of(action)).IsDown();

    private static float Axis(string action) => Bindings.KeyOf(action).IsDown() ? 1f : 0f;
}

/// <summary>One specific gamepad (split-screen).</summary>
public sealed class JoypadInput : PlayerInput
{
    private const float DeadZone = 0.2f;
    private readonly int _device;

    public JoypadInput(int device) => _device = device;

    public override string DeviceName => $"Gamepad {_device + 1}";
    public override bool UsesMouse => false;

    protected override Vector2 ReadMove() => Stick(JoyAxis.LeftX, JoyAxis.LeftY);
    protected override Vector2 ReadLook() => Stick(JoyAxis.RightX, JoyAxis.RightY);

    protected override bool RawHeld(GameAction action) => Bindings.PadOf(ActionNames.Of(action)).IsDown(_device);

    private Vector2 Stick(JoyAxis x, JoyAxis y)
    {
        var v = new Vector2(Input.GetJoyAxis(_device, x), Input.GetJoyAxis(_device, y));
        return v.Length() < DeadZone ? Vector2.Zero : v.LimitLength(1f);
    }
}

/// <summary>A split-screen slot with no device: the fairy just stands still.</summary>
public sealed class NoInput : PlayerInput
{
    public override string DeviceName => "No device";
    public override bool UsesMouse => false;
    protected override Vector2 ReadMove() => Vector2.Zero;
    protected override Vector2 ReadLook() => Vector2.Zero;
    protected override bool RawHeld(GameAction action) => false;
}
