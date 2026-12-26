using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CoopWalk.Debugging;

/// <summary>
/// "--lobby-test" (with --lobby): choosing fairies, with fake gamepads. With --split=2 two friends at one
/// screen; with --host a player alone who waits for the two of a machine that joins with --couch=2, and then
/// for one who joins once the game has started.
/// </summary>
public partial class LobbyTest : TestScenario
{
    // Ids no real gamepad has
    private const int PadA = 40;
    private const int PadB = 41;

    protected override string Label => "Lobby test";
    protected override bool CanStart => Game.LobbyPlayers.IsOpen && Seat(0) != null;

    private Lobby Lobby => Game.Lobby;

    // Before the session starts, which already hands out devices
    public override void _Ready() => Game.Locals.Hotplug.UsablePads = () => new List<int> { PadA, PadB };

    protected override Task Run() => Game.Offline ? Couch() : Game.IsServer ? Host() : Lobby.Gathering ? Two() : Late();

    private async Task Couch()
    {
        Report("two at one screen look at different fairies, and nobody has one", Lobby.Seats.Count == 2 && Game.Roster.BotCount == 4
            && Seat(0)?.Fairy == FairyType.Heavy && Seat(1)?.Fairy == FairyType.Small);
        await Tap(PadB, JoyButton.DpadLeft);
        await Tap(PadA, JoyButton.A);
        await Tap(PadB, JoyButton.A);
        Report("the first to confirm has her", Seat(0) is { Ready: true, Fairy: FairyType.Heavy } && Seat(1) is { Ready: false, Fairy: FairyType.Heavy });
        await Tap(PadA, JoyButton.DpadRight);
        Report("who has chosen stays with her", Seat(0) is { Ready: true, Fairy: FairyType.Heavy });
        await Tilt(PadB);
        await Tilt(PadB);
        await Tap(PadB, JoyButton.A);
        Report("everyone ready starts the countdown", Seat(1) is { Ready: true, Fairy: FairyType.Swift } && Lobby.Countdown > 0);
        await Tap(PadB, JoyButton.B);
        Report("giving her back stops it", Seat(1) is { Ready: false } && Lobby.Countdown == 0);

        await Key(Godot.Key.Enter);
        Report("a third friend joins with the keyboard", Seat(2) is { Ready: false } && Lobby.Seats.Count == 3);
        await Key(Godot.Key.Escape);
        Report("and leaves again, without pausing", Seat(2) == null && Lobby.Seats.Count == 2 && !Game.Pause.IsOpen);

        await Tap(PadB, JoyButton.A);
        await Wait(1.5);
        Report("nobody plays before the countdown ends", Game.Roster.BotCount == 4 && Game.LobbyPlayers.IsOpen);
        await Until(() => !Game.LobbyPlayers.IsOpen);
        var slots = Game.Locals.Slots;
        Report("each gets the fairy they chose, with their own gamepad", slots.Count == 2 && Game.Roster.BotCount == 2
            && slots[0].Rig.Target?.Fairy == FairyType.Heavy && slots[0].Device == InputDevice.Gamepad(PadA)
            && slots[1].Rig.Target?.Fairy == FairyType.Swift && slots[1].Device == InputDevice.Gamepad(PadB));
    }

    private async Task Host()
    {
        await Key(Godot.Key.Enter);
        await Wait(4);
        Report("an online host alone waits for friends", Seat(0) is { Ready: true, Fairy: FairyType.Heavy } && Lobby.Gathering && Lobby.Countdown == 0);
        await Until(() => Lobby.Seats.Count == 3);
        await Until(() => !Game.LobbyPlayers.IsOpen);
        long peer = Multiplayer.GetPeers().FirstOrDefault();
        Report("the game starts once the friends are ready", Game.Roster.FairyOf(1)?.Fairy == FairyType.Heavy
            && Game.Roster.FairyOf(peer)?.Fairy == FairyType.Small && Game.Roster.FairyOf(PlayerId.Of(peer, 1))?.Fairy == FairyType.Swift);
        await Until(() => Lobby.Seats.Count == 1);
        Report("who joins later chooses while the others play", !Lobby.Gathering && Game.Roster.BotCount == 1 && !Game.LobbyPlayers.IsOpen);
        await Until(() => Game.Roster.BotCount == 0);
        Report("and gets the fairy that was left", Lobby.Seats.Count == 0 && Game.Roster.All.Select(f => f.PlayerName).Distinct().Count() == 4);
    }

    /// <summary>Two players at the machine that joins while the host is choosing.</summary>
    private async Task Two()
    {
        await Until(() => Seat(1) != null);
        await Tap(PadA, JoyButton.DpadLeft);
        await Tap(PadA, JoyButton.A);
        await Wait(0.5);
        Report("the host's fairy is taken", Seat(0) is { Ready: false, Fairy: FairyType.Heavy });
        await Tap(PadA, JoyButton.DpadRight);
        await Wait(0.3);
        await Tap(PadA, JoyButton.A);
        await Wait(2);
        Report("the group waits for the second one here", Lobby.Gathering && Lobby.Countdown == 0 && Seat(0) is { Ready: true });
        await Tap(PadB, JoyButton.A);
        await Until(() => Lobby.Countdown > 0);
        Report("the countdown is seen here too", Lobby.Countdown > 0);
        await Until(() => !Game.LobbyPlayers.IsOpen);
        var slots = Game.Locals.Slots;
        Report("both get their fairies", slots.Count == 2 && slots[0].Rig.Target?.Fairy == FairyType.Small && slots[1].Rig.Target?.Fairy == FairyType.Swift
            && slots[1].Device == InputDevice.Gamepad(PadB));
    }

    private async Task Late()
    {
        Report("a late friend sees who is taken", Game.LobbyPlayers.IsOpen && Lobby.Taken(FairyType.Heavy) && Lobby.Taken(FairyType.Small)
            && Lobby.Taken(FairyType.Swift) && Seat(0)?.Fairy == FairyType.Lantern);
        await Key(Godot.Key.Left);
        await Key(Godot.Key.Enter);
        await Wait(0.5);
        Report("a fairy in play cannot be chosen", Seat(0) is { Ready: false, Fairy: FairyType.Swift });
        await Key(Godot.Key.Right);
        await Wait(1.5); // the host looks at the game meanwhile
        await Key(Godot.Key.Enter);
        await Until(() => !Game.LobbyPlayers.IsOpen);
        Report("and goes straight in with the one left", Game.Locals.Primary.Target?.Fairy == FairyType.Lantern);
    }

    private LobbySeat? Seat(int seat) => Lobby.Find(PlayerId.Of(Game.LocalPeer, seat));

    private async Task Until(Func<bool> done)
    {
        for (int i = 0; i < 400 && !done(); i++) await Wait(0.1);
    }

    private async Task Tap(int pad, JoyButton button)
    {
        Input.ParseInputEvent(new InputEventJoypadButton { Device = pad, ButtonIndex = button, Pressed = true });
        await Wait(0.1);
        Input.ParseInputEvent(new InputEventJoypadButton { Device = pad, ButtonIndex = button, Pressed = false });
        await Wait(0.1);
    }

    /// <summary>The stick to the right and back, through several values: one step.</summary>
    private async Task Tilt(int pad)
    {
        foreach (float value in new[] { 0.4f, 0.7f, 1f, 0.6f, 0f })
        {
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = pad, Axis = JoyAxis.LeftX, AxisValue = value });
            await Wait(0.05);
        }
    }

    private async Task Key(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true });
        await Wait(0.1);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = false });
        await Wait(0.1);
    }
}
