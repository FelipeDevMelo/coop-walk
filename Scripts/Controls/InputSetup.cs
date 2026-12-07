using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Controls;

/// <summary>
/// Registers all input actions in code (keyboard + mouse + gamepad) so that
/// bindings live in one place and the project file stays clean.
/// </summary>
public static class InputSetup
{
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string MoveForward = "move_forward";
    public const string MoveBack = "move_back";
    public const string CamLeft = "cam_left";
    public const string CamRight = "cam_right";
    public const string CamUp = "cam_up";
    public const string CamDown = "cam_down";
    public const string Jump = "jump";
    public const string Swap = "swap";
    public const string SwapCycle = "swap_cycle";
    public const string Magic = "magic";
    public const string Grab = "grab";
    public const string Throw = "throw";
    public const string BotToggle = "bot_toggle";
    public const string BotsFollowAll = "bots_follow_all";
    public const string BotsWaitAll = "bots_wait_all";
    public const string PushToTalk = "push_to_talk";
    public const string ToggleOpenMic = "toggle_open_mic";
    public const string InviteFriends = "invite_friends";
    public const string Pause = "pause";

    /// <summary>An input map event with this device matches every gamepad, not only the first.</summary>
    private const int AnyDevice = -1;

    /// <summary>
    /// The connected devices that really are gamepads. Some controllers also expose extra USB
    /// interfaces with no button mapping, which would take a split-screen player's place.
    /// If nothing has a mapping, all are returned so an unusual gamepad can still be tried.
    /// </summary>
    public static List<int> Gamepads()
    {
        var all = Input.GetConnectedJoypads().ToList();
        var mapped = all.Where(Input.IsJoyKnown).ToList();
        return mapped.Count > 0 ? mapped : all;
    }

    public static void Register()
    {
        // Movement: WASD / left stick
        Bind(MoveLeft, Key.A, JoyAxis.LeftX, -1f);
        Bind(MoveRight, Key.D, JoyAxis.LeftX, 1f);
        Bind(MoveForward, Key.W, JoyAxis.LeftY, -1f);
        Bind(MoveBack, Key.S, JoyAxis.LeftY, 1f);

        // Camera: mouse is handled directly; the right stick uses these actions
        BindAxis(CamLeft, JoyAxis.RightX, -1f);
        BindAxis(CamRight, JoyAxis.RightX, 1f);
        BindAxis(CamUp, JoyAxis.RightY, -1f);
        BindAxis(CamDown, JoyAxis.RightY, 1f);

        // Jump / fly: Space / gamepad A
        Ensure(Jump);
        InputMap.ActionAddEvent(Jump, new InputEventKey { PhysicalKeycode = Key.Space });
        InputMap.ActionAddEvent(Jump, new InputEventJoypadButton { Device = AnyDevice, ButtonIndex = JoyButton.A });

        // Swap to the bot fairy under the crosshair: E / gamepad Y
        BindButton(Swap, Key.E, JoyButton.Y);
        // Fallback: cycle to the next free bot fairy: Q / gamepad LB
        BindButton(SwapCycle, Key.Q, JoyButton.LeftShoulder);

        // Flower magic, held while in use: left mouse button / right trigger
        Ensure(Magic);
        InputMap.ActionAddEvent(Magic, new InputEventMouseButton { ButtonIndex = MouseButton.Left });
        InputMap.ActionAddEvent(Magic, new InputEventJoypadMotion { Device = AnyDevice, Axis = JoyAxis.TriggerRight, AxisValue = 1f });

        // Grab / help carry a heavy object, held: F / gamepad X (Heavy can also use her magic button)
        BindButton(Grab, Key.F, JoyButton.X);

        // Heavy's charged throw, held then released: right mouse button / gamepad RB
        Ensure(Throw);
        InputMap.ActionAddEvent(Throw, new InputEventMouseButton { ButtonIndex = MouseButton.Right });
        InputMap.ActionAddEvent(Throw, new InputEventJoypadButton { Device = AnyDevice, ButtonIndex = JoyButton.RightShoulder });

        // Bot orders: toggle follow/wait on the bot you aim at, or order all bots at once
        BindButton(BotToggle, Key.C, JoyButton.B);
        BindButton(BotsFollowAll, Key.Z, JoyButton.DpadUp);
        BindButton(BotsWaitAll, Key.V, JoyButton.DpadDown);

        // Voice: hold T / left stick click to talk; M / D-pad left toggles open mic (voice activation)
        BindButton(PushToTalk, Key.T, JoyButton.LeftStick);
        BindButton(ToggleOpenMic, Key.M, JoyButton.DpadLeft);

        // Steam: open the overlay's invite dialog for our lobby
        BindButton(InviteFriends, Key.F2, JoyButton.Back);

        // Pause menu: Esc / gamepad Start
        BindButton(Pause, Key.Escape, JoyButton.Start);

        // The engine's menu actions move focus with a gamepad but have no button to press or go back
        AddMenuButton("ui_accept", JoyButton.A);
        AddMenuButton("ui_cancel", JoyButton.B);
    }

    private static void AddMenuButton(string action, JoyButton button)
    {
        var press = new InputEventJoypadButton { Device = AnyDevice, ButtonIndex = button };
        if (!InputMap.ActionHasEvent(action, press)) InputMap.ActionAddEvent(action, press);
    }

    private static void BindButton(string action, Key key, JoyButton button)
    {
        Ensure(action);
        InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
        InputMap.ActionAddEvent(action, new InputEventJoypadButton { Device = AnyDevice, ButtonIndex = button });
    }

    private static void Ensure(string action)
    {
        if (!InputMap.HasAction(action)) InputMap.AddAction(action, 0.2f);
    }

    private static void Bind(string action, Key key, JoyAxis axis, float value)
    {
        Ensure(action);
        InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
        InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Device = AnyDevice, Axis = axis, AxisValue = value });
    }

    private static void BindAxis(string action, JoyAxis axis, float value)
    {
        Ensure(action);
        InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Device = AnyDevice, Axis = axis, AxisValue = value });
    }
}
