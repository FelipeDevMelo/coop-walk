using Godot;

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
        InputMap.ActionAddEvent(Jump, new InputEventJoypadButton { ButtonIndex = JoyButton.A });

        // Swap to the bot fairy under the crosshair: E / gamepad Y
        BindButton(Swap, Key.E, JoyButton.Y);
        // Fallback: cycle to the next free bot fairy: Q / gamepad LB
        BindButton(SwapCycle, Key.Q, JoyButton.LeftShoulder);

        // Flower magic, held while in use: left mouse button / right trigger
        Ensure(Magic);
        InputMap.ActionAddEvent(Magic, new InputEventMouseButton { ButtonIndex = MouseButton.Left });
        InputMap.ActionAddEvent(Magic, new InputEventJoypadMotion { Axis = JoyAxis.TriggerRight, AxisValue = 1f });

        // Grab / help carry a heavy object, held: F / gamepad X (Heavy can also use her magic button)
        BindButton(Grab, Key.F, JoyButton.X);

        // Heavy's charged throw, held then released: right mouse button / gamepad RB
        Ensure(Throw);
        InputMap.ActionAddEvent(Throw, new InputEventMouseButton { ButtonIndex = MouseButton.Right });
        InputMap.ActionAddEvent(Throw, new InputEventJoypadButton { ButtonIndex = JoyButton.RightShoulder });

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
    }

    private static void BindButton(string action, Key key, JoyButton button)
    {
        Ensure(action);
        InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
        InputMap.ActionAddEvent(action, new InputEventJoypadButton { ButtonIndex = button });
    }

    private static void Ensure(string action)
    {
        if (!InputMap.HasAction(action)) InputMap.AddAction(action, 0.2f);
    }

    private static void Bind(string action, Key key, JoyAxis axis, float value)
    {
        Ensure(action);
        InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
        InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Axis = axis, AxisValue = value });
    }

    private static void BindAxis(string action, JoyAxis axis, float value)
    {
        Ensure(action);
        InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Axis = axis, AxisValue = value });
    }
}
