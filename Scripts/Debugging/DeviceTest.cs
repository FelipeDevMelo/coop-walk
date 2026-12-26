using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--device-test" (4-player split-screen): checks the device assignment rules, then joins, unplugs
/// and plugs back a fake gamepad in the running session. Needs no real gamepads.
/// </summary>
public partial class DeviceTest : TestScenario
{
    // Ids no real gamepad has
    private const int PadA = 40;
    private const int PadB = 41;

    private static readonly InputDevice Kb = InputDevice.Keyboard;
    private static readonly InputDevice None = InputDevice.None;
    private static readonly InputDevice A = InputDevice.Gamepad(PadA);
    private static readonly InputDevice B = InputDevice.Gamepad(PadB);

    protected override string Label => "Device test";
    protected override bool CanStart => Game.Offline && Game.Locals.Slots.Count == 4;

    protected override async Task Run()
    {
        Report("default devices", DefaultDevices());
        Report("choosing devices", ChoosingDevices());
        Report("unplug and replug rules", UnplugAndReplug());
        Report("gamepad presses menu buttons", Presses(JoyButton.A, "ui_accept") && Presses(JoyButton.B, "ui_cancel"));
        // Otherwise a thrown Sumare only flies when player 1 plays her
        Report("every player's fairy is moved by this machine", Game.Roster.All.All(f => f.IsMultiplayerAuthority()));
        await LiveSession();
    }

    private static bool Presses(JoyButton button, string action) =>
        InputMap.EventIsAction(new InputEventJoypadButton { ButtonIndex = button, Pressed = true }, action);

    private static bool Is(InputDevice[] devices, params InputDevice[] expected) => devices.SequenceEqual(expected);

    private static bool DefaultDevices()
    {
        var plan = new DevicePlan();
        return Is(plan.Resolve(2, new int[0]), Kb, None)
            && Is(plan.Resolve(2, new[] { PadA }), Kb, A)
            && Is(plan.Resolve(2, new[] { PadA, PadB }), A, B)
            && Is(plan.Resolve(4, new[] { PadA, PadB }), Kb, A, B, None);
    }

    private static bool ChoosingDevices()
    {
        var one = new[] { PadA };
        var plan = new DevicePlan();
        plan.Cycle(0, 1, 2, one); // player 1 takes player 2's gamepad: they swap
        bool swapped = Is(plan.Resolve(2, one), A, Kb);
        bool unplugged = Is(plan.Resolve(2, new int[0]), None, Kb); // player 2 keeps the keyboard
        bool remembered = Is(plan.Resolve(2, one), A, Kb);
        plan.Cycle(0, 1, 2, one); // past the last gamepad: no device
        bool nothing = Is(plan.Resolve(2, one), None, Kb);
        bool unique = Is(plan.Resolve(4, new[] { PadA, PadB }), None, Kb, A, B);

        var back = new DevicePlan();
        back.Cycle(1, -1, 2, new int[0]); // player 2 takes the keyboard from player 1
        bool taken = Is(back.Resolve(2, new int[0]), None, Kb);
        bool later = Is(back.Resolve(2, one), A, Kb);
        return swapped && unplugged && remembered && nothing && unique && taken && later;
    }

    private static bool UnplugAndReplug()
    {
        var seats = new DeviceSeats(new[] { A, B, None });
        bool unknown = seats.Disconnect(7) == -1 && seats.Connect(PadA) == -1;
        bool lost = seats.Disconnect(PadB) == 1 && seats.Lost(1) && seats[1] == None;
        // A new gamepad goes to the player who lost one, not to the one who never had any
        bool replaced = seats.Connect(7) == 1 && !seats.Lost(1) && seats.Connect(8) == -1;
        bool joined = seats.Claim(A) == -1 && seats.Claim(Kb) == 2 && seats[2] == Kb && !seats.AnyoneWaiting;
        // With two players waiting, each gets their own gamepad back
        seats.Disconnect(PadA);
        seats.Disconnect(7);
        bool own = seats.Connect(7) == 1 && seats.Connect(PadA) == 0;
        return unknown && lost && replaced && joined && own;
    }

    private async Task LiveSession()
    {
        var hotplug = Game.Locals.Hotplug;
        hotplug.UsablePads = () => new List<int> { PadA, PadB };
        hotplug.Seat(new[] { Kb, None, None, None });
        var rig = Game.Locals.Slots[1].Rig;
        bool Uses(InputDevice device) =>
            Game.Roster.FairyOf(PlayerId.Of(1, 1)).Controls is { } c && c == rig.Controls && c.DeviceName == device.Name;

        Report("waiting player is told", Uses(None) && rig.DeviceNotice.StartsWith("No device"));

        Press(true);
        await Wait(0.2);
        Press(false);
        Report("button press claims a gamepad", Uses(A) && rig.DeviceNotice == "");

        hotplug.OnJoyConnectionChanged(PadA, false);
        Report("unplugged player is told", Uses(None) && rig.DeviceNotice.StartsWith("Gamepad disconnected"));

        hotplug.OnJoyConnectionChanged(PadA, true);
        await Wait(1.0);
        Report("plugging back in returns the gamepad", Uses(A) && rig.DeviceNotice == "");
    }

    private static void Press(bool pressed) =>
        Input.ParseInputEvent(new InputEventJoypadButton { Device = PadA, ButtonIndex = JoyButton.A, Pressed = pressed });
}
