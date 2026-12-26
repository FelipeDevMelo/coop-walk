using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--couch-test" (test course, online): friends sharing a screen in an online game, with fake gamepads.
/// The host starts alone: a gamepad is plugged in, offered a place and joins, plays, leaves and comes back.
/// With "--join --couch=2" two players arrive together and the second one plays, as a client; if the
/// host left a bot, she swaps to it.
/// </summary>
public partial class CouchTest : TestScenario
{
    // Ids no real gamepad has
    private const int PadA = 40;
    private const int PadB = 41;

    protected override string Label => "Couch test";
    protected override bool CanStart => Game.Levels.Current != null && Game.Locals.Primary.Target != null
        && (Game.IsServer || Game.Locals.Slots.Count == 2);

    // Before the session starts, which already hands out devices
    public override void _Ready() => Game.Locals.Hotplug.UsablePads = () => new List<int> { PadA, PadB };

    protected override Task Run() => Game.IsServer ? RunHost() : RunClient();

    private async Task RunHost()
    {
        var first = Game.Locals.Slots[0];
        await Wait(1);
        Game.Locals.Hotplug.OnJoyConnectionChanged(PadA, true);
        await Wait(1);
        Report("a gamepad plugged in is offered a place, and nothing splits yet", first.Rig.JoinOffer != "" && !Game.Locals.IsSplit);

        await Tap(PadA, JoyButton.Start);
        await Wait(0.5);
        var second = Game.Locals.Slots.Last();
        Report("Start on it joins, without pausing", Game.Locals.Slots.Count == 2 && !Game.Pause.IsOpen && first.Rig.JoinOffer == "");
        Report("each keeps a device", first.Device.IsKeyboard && second.Device == InputDevice.Gamepad(PadA));
        Report("the friend has a fairy of this machine", Game.Roster.FairyOf(PlayerId.Of(1, 1)) is { Role: ControlRole.LocalPlayer } f && f == second.Rig.Target && f.IsMultiplayerAuthority());
        await Walks("the friend walks alone", second, first);

        Game.Pause.Open();
        Report("the pause menu does not stop an online game", !GetTree().Paused);
        Game.Pause.Resume();

        var left = second.Rig.Target;
        Game.Couch.Leave(1);
        await Wait(0.5);
        Report("the friend leaves, her fairy is a bot and the screen is whole", !Game.Locals.IsSplit && left.IsBot && left.Role == ControlRole.Bot
            && first.Controls is ActionInput && first.Rig.Target != null && first.Rig.Camera.IsCurrent());

        // From the pause menu, with no gamepad just plugged in
        Game.Pause.Open();
        Game.Couch.Adding = true;
        await Tap(PadA, JoyButton.Start);
        Game.Couch.Adding = false;
        await Wait(0.5);
        Report("a friend joins from the pause menu", Game.Locals.Slots.Count == 2 && !Game.Pause.IsOpen);

        // The other machine brings two more
        for (int i = 0; i < 120 && Game.Roster.BotCount > 0; i++) await Wait(0.5);
        long peer = Multiplayer.GetPeers().FirstOrDefault();
        var guest = Game.Roster.FairyOf(PlayerId.Of(peer, 1));
        Report("two from another machine: four players, no bots", Game.Roster.BotCount == 0 && guest is { Role: ControlRole.Remote });
        Report("everyone has a name of their own", Game.Roster.All.Select(a => a.PlayerName).Where(n => n != "").Distinct().Count() == 4);
        Game.Locals.Hotplug.OnJoyConnectionChanged(PadB, true);
        await Wait(1);
        Report("a full game offers no place", first.Rig.JoinOffer == "");

        var from = guest.GlobalPosition;
        bool moved = false;
        for (int i = 0; i < 40 && !moved; i++)
        {
            await Wait(0.25);
            moved = guest.GlobalPosition.DistanceTo(from) > 1f;
        }
        Report("the other machine's second player is seen walking", moved);

        for (int i = 0; i < 80 && Game.Roster.FairyOf(PlayerId.Of(peer, 1)) != null; i++) await Wait(0.25);
        Report("she leaves, and only her fairy becomes a bot", Game.Roster.BotCount == 1 && Game.Roster.FairyOf(peer) != null);
        for (int i = 0; i < 120 && Game.Roster.FairyOf(peer) != null; i++) await Wait(0.25);
        Report("their machine leaves, and this one's players stay", Game.Roster.BotCount == 2 && Game.Locals.Slots.All(s => s.Rig.Target != null));
    }

    private async Task RunClient()
    {
        var first = Game.Locals.Slots[0];
        var second = Game.Locals.Slots[1];
        Report("two players arrive together", first.Rig.Target != null && second.Rig.Target != null && first.Rig.Target != second.Rig.Target);
        await Wait(5); // the host looks around first
        await Walks("the second player walks alone", second, first);
        if (Game.Roster.BotCount > 0)
        {
            await Swaps(second, first);
            return;
        }
        await Wait(4); // time for the third machine to be refused

        Game.Couch.Leave(1);
        await Wait(1);
        Report("the second player leaves", !Game.Locals.IsSplit && first.Rig.Target != null && Game.Roster.BotCount == 1);

        Game.Couch.Offer(PadB);
        await Tap(PadB, JoyButton.Start);
        await Wait(1);
        Report("and comes back with another gamepad", Game.Locals.Slots.Count == 2 && Game.Locals.Slots[1].Device == InputDevice.Gamepad(PadB)
            && Game.Locals.Slots[1].Rig.Target != null && Game.Roster.BotCount == 0);
    }

    /// <summary>With a bot left to swap to: the host must take the request as hers, not as the first player's.</summary>
    private async Task Swaps(LocalSlot second, LocalSlot first)
    {
        var (hers, theirs) = (second.Rig.Target, first.Rig.Target);
        await Tap(second.Device.Pad, JoyButton.LeftShoulder);
        await Wait(1);
        Report("the second player swaps fairies, the first keeps theirs", second.Rig.Target != null && second.Rig.Target != hers && first.Rig.Target == theirs && hers.IsBot);
    }

    /// <summary>Tilts the stick of one player's gamepad: she moves and the other one does not.</summary>
    private async Task Walks(string what, LocalSlot walker, LocalSlot other)
    {
        var from = walker.Rig.Target.GlobalPosition;
        var still = other.Rig.Target.GlobalPosition;
        Tilt(walker.Device.Pad, -1f);
        await Wait(1.5);
        Tilt(walker.Device.Pad, 0f);
        Report(what, walker.Rig.Target.GlobalPosition.DistanceTo(from) > 1f && other.Rig.Target.GlobalPosition.DistanceTo(still) < 0.5f);
    }

    private static void Tilt(int pad, float value) =>
        Input.ParseInputEvent(new InputEventJoypadMotion { Device = pad, Axis = JoyAxis.LeftY, AxisValue = value });

    private async Task Tap(int pad, JoyButton button)
    {
        Input.ParseInputEvent(new InputEventJoypadButton { Device = pad, ButtonIndex = button, Pressed = true });
        await Wait(0.1);
        Input.ParseInputEvent(new InputEventJoypadButton { Device = pad, ButtonIndex = button, Pressed = false });
    }
}
