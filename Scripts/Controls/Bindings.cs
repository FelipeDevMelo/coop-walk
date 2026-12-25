using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Controls;

/// <summary>An action the player can rebind. A pad default of None means the stick does it.</summary>
public sealed record Rebindable(string Action, string Label, InputCode DefaultKey, InputCode DefaultPad);

/// <summary>
/// The player's key and button choices, saved in user://bindings.cfg. It keeps the input map up to
/// date and is what split-screen devices and on-screen hints read, so a change shows everywhere.
/// Pause, invite, report, the sticks and the menu buttons are fixed.
/// </summary>
public static class Bindings
{
    private const string KeySection = "keyboard";
    private const string PadSection = "gamepad";

    /// <summary>Where the choices are saved; tests point it elsewhere so they never touch the player's.</summary>
    public static string Path { get; set; } = "user://bindings.cfg";

    public static IReadOnlyList<Rebindable> All { get; } = new Rebindable[]
    {
        new(InputSetup.MoveForward, "Move forward", InputCode.Of(Key.W), InputCode.None),
        new(InputSetup.MoveBack, "Move back", InputCode.Of(Key.S), InputCode.None),
        new(InputSetup.MoveLeft, "Move left", InputCode.Of(Key.A), InputCode.None),
        new(InputSetup.MoveRight, "Move right", InputCode.Of(Key.D), InputCode.None),
        new(InputSetup.Jump, "Jump / fly", InputCode.Of(Key.Space), InputCode.Of(JoyButton.A)),
        new(InputSetup.Magic, "Flower magic", InputCode.Of(MouseButton.Left), InputCode.Of(JoyAxis.TriggerRight)),
        new(InputSetup.Throw, "Throw / dash", InputCode.Of(MouseButton.Right), InputCode.Of(JoyButton.RightShoulder)),
        new(InputSetup.Grab, "Grab and carry", InputCode.Of(Key.F), InputCode.Of(JoyButton.X)),
        new(InputSetup.Swap, "Swap to aimed fairy", InputCode.Of(Key.E), InputCode.Of(JoyButton.Y)),
        new(InputSetup.SwapCycle, "Swap to next fairy", InputCode.Of(Key.Q), InputCode.Of(JoyButton.LeftShoulder)),
        new(InputSetup.BotToggle, "Bot follow / wait", InputCode.Of(Key.C), InputCode.Of(JoyButton.B)),
        new(InputSetup.BotsFollowAll, "All bots follow", InputCode.Of(Key.Z), InputCode.Of(JoyButton.DpadUp)),
        new(InputSetup.BotsWaitAll, "All bots wait", InputCode.Of(Key.V), InputCode.Of(JoyButton.DpadDown)),
        new(InputSetup.Help, "Ask a bot for help", InputCode.Of(Key.G), InputCode.Of(JoyButton.DpadRight)),
        new(InputSetup.PushToTalk, "Talk (hold)", InputCode.Of(Key.T), InputCode.Of(JoyButton.LeftStick)),
        new(InputSetup.ToggleOpenMic, "Open mic on / off", InputCode.Of(Key.M), InputCode.Of(JoyButton.DpadLeft)),
    };

    /// <summary>Inputs that already mean something fixed and cannot be given to an action.</summary>
    private static readonly InputCode[] Reserved =
    {
        InputCode.Of(Key.Escape), InputCode.Of(Key.F2), InputCode.Of(Key.F9),
        InputCode.Of(JoyButton.Start), InputCode.Of(JoyButton.Back), InputCode.Of(JoyButton.Guide),
    };

    private static readonly Dictionary<string, InputCode> Keys = All.ToDictionary(b => b.Action, b => b.DefaultKey);
    private static readonly Dictionary<string, InputCode> Pads = All.ToDictionary(b => b.Action, b => b.DefaultPad);

    public static InputCode KeyOf(string action) => Keys.GetValueOrDefault(action);
    public static InputCode PadOf(string action) => Pads.GetValueOrDefault(action);

    /// <summary>Which device hints name. Set for each view before its hints are written.</summary>
    public static bool HintsForPad { get; set; }

    /// <summary>The input to press, for hints: "F", or "X" on a gamepad.</summary>
    public static string Hint(string action) => (HintsForPad ? PadOf(action) : KeyOf(action)).Name;

    /// <summary>Both devices at once, for signs in the world: "F / X".</summary>
    public static string HintBoth(string action) => $"{KeyOf(action).Name} / {PadOf(action).Name}";

    public static bool IsReserved(InputCode code) => Reserved.Contains(code);

    /// <summary>
    /// Binds an action. If another action used that input, it takes the old one, so nothing is ever
    /// left without a binding or doubled.
    /// </summary>
    public static void Set(string action, InputCode code)
    {
        if (code == InputCode.None || IsReserved(code)) return;
        var table = code.Kind is InputKind.Key or InputKind.Mouse ? Keys : Pads;
        if (!table.TryGetValue(action, out var old) || old == InputCode.None) return;
        foreach (var other in table.Keys.ToList())
            if (other != action && table[other] == code)
            {
                table[other] = old;
                Apply(other);
            }
        table[action] = code;
        Apply(action);
    }

    public static void Reset()
    {
        foreach (var binding in All)
        {
            Keys[binding.Action] = binding.DefaultKey;
            Pads[binding.Action] = binding.DefaultPad;
        }
        ApplyAll();
    }

    /// <summary>Writes the keys and buttons into the input map, leaving the stick events alone.</summary>
    public static void ApplyAll()
    {
        foreach (var binding in All) Apply(binding.Action);
    }

    private static void Apply(string action)
    {
        if (!InputMap.HasAction(action)) return;
        bool stickMoves = PadOf(action) == InputCode.None;
        foreach (var existing in InputMap.ActionGetEvents(action))
            if (!stickMoves || existing is not InputEventJoypadMotion) InputMap.ActionEraseEvent(action, existing);
        foreach (var code in new[] { KeyOf(action), PadOf(action) })
            if (code.ToEvent() is { } input) InputMap.ActionAddEvent(action, input);
    }

    public static void Load()
    {
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok) return;
        foreach (var binding in All)
        {
            Keys[binding.Action] = InputCode.Parse(
                file.GetValue(KeySection, binding.Action, "").AsString(), binding.DefaultKey);
            Pads[binding.Action] = InputCode.Parse(
                file.GetValue(PadSection, binding.Action, "").AsString(), binding.DefaultPad);
        }
        ApplyAll();
    }

    public static void Save()
    {
        var file = new ConfigFile();
        foreach (var binding in All)
        {
            file.SetValue(KeySection, binding.Action, KeyOf(binding.Action).ToString());
            file.SetValue(PadSection, binding.Action, PadOf(binding.Action).ToString());
        }
        var error = file.Save(Path);
        if (error != Error.Ok) GD.Print($"Could not save bindings: {error}");
    }
}
