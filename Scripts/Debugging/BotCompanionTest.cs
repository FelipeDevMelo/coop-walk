using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--bots-test" (hosting as Swift, three bots): one player and three bot companions, in the Heavy lab or in
/// Level 1 (alone or inside the forest).
/// In the Heavy lab the player asks for help with ropes, jars and a bot, and pulls at the boulder.
/// </summary>
public partial class BotCompanionTest : TestScenario
{
    protected override string Label => "Bots test";
    protected override bool CanStart => Game.Levels.CurrentId switch
    {
        "heavylab" => Game.Locals.Primary.Target?.Fairy == FairyType.Swift,
        "mandacaru" or "forest" => Game.Locals.Primary.Target?.Fairy == FairyType.Lantern,
        _ => false,
    };

    private long Me => Game.Locals.Slots[0].Id;
    private Node Level => Game.Levels.Current;

    /// <summary>Level 1 hosted alone, or inside the forest where it hangs 26 m under the hub (the world as played).</summary>
    private Node LevelOne => Game.Levels.CurrentId == "forest" ? Level.GetNode("Mandacaru") : Level;
    private Vector3 LevelOneOffset => Game.Levels.CurrentId == "forest" ? Vector3.Down * Levels.Mandacaru.MandacaruLevel.HubDrop : Vector3.Zero;

    protected override async Task Run()
    {
        await Wait(1.5);
        if (Game.Levels.CurrentId is "mandacaru" or "forest") await Mandacaru();
        else await HeavyLab();
        GetTree().Quit();
    }

    private async Task HeavyLab()
    {
        var me = Game.Locals.Primary.Target;
        var heavy = Game.Roster[FairyType.Heavy];

        // A rope too far from its gate: Heavy is asked to hold it
        var farGate = Level.GetNode<Door>("FarGate");
        Place(me, new Vector3(18, 0.1f, 3));
        await Wait(1);
        Game.Bots.Ask(Me, -1, Level.GetNode<Node3D>("RopeFar").GlobalPosition + Vector3.Up * 2);
        await Until(() => farGate.Open, 30);
        Report("asked Heavy holds the far rope", farGate.Open && heavy.Hanging);

        // Two jars behind a wall: asked one at a time, she throws a stone at each
        var jarGate = Level.GetNode<Door>("JarGate");
        Place(me, new Vector3(0, 0.1f, -6));
        await Wait(1);
        foreach (var name in new[] { "GateJarA", "GateJarB" })
        {
            var jar = Level.GetNode<Jar>(name);
            Game.Bots.Ask(Me, -1, jar.GlobalPosition);
            await Until(() => jar.Broken, 60);
            Report($"asked Heavy breaks {name}", jar.Broken);
        }
        Report("the jar gate opens", jarGate.Open);

        // Aiming at a bot: she comes over
        var lantern = Game.Roster[FairyType.Lantern];
        Place(me, new Vector3(-4, 0.1f, 18));
        Game.Bots.Ask(Me, (int)FairyType.Lantern, me.GlobalPosition);
        await Until(() => lantern.GlobalPosition.DistanceTo(me.GlobalPosition) < 4f, 30);
        Report("an asked bot comes over", lantern.GlobalPosition.DistanceTo(me.GlobalPosition) < 4f);

        // Pulling at the boulder alone: a bot comes to help lift it
        var boulder = Level.GetNode<HeavyObject>("Boulder");
        Place(me, boulder.GlobalPosition + new Vector3(0, -0.8f, 1.6f));
        me.Rotation = Vector3.Zero;
        await Wait(0.5);
        Input.ActionPress(InputSetup.Grab);
        await Until(() => boulder.IsLifted, 30);
        Report("a bot helps carry the boulder", boulder.IsLifted);
        Input.ActionRelease(InputSetup.Grab);
        await Wait(1);
    }

    /// <summary>
    /// Level 1 valley, playing Irupe: a friend rides Ipe's seed up to the chest, the player's light wakes
    /// the frog, Sumare hauls the bridge up with the tongue and Jaru locks it with a stone.
    /// </summary>
    private async Task Mandacaru()
    {
        var me = Game.Locals.Primary.Target;
        var chest = LevelOne.GetNode<TreasureChest>("Chest");
        var seed = LevelOne.GetNode<GrowPlant>("ChestSeed");
        Place(me, seed.GlobalPosition + new Vector3(-5, 0.5f, 3));
        foreach (var fairy in Game.Roster.All.Where(f => f.IsBot))
            Place(fairy, Levels.Mandacaru.Terrain.OnPath(-42 + (int)fairy.Fairy * 1.5f) + LevelOneOffset + Vector3.Up * 0.5f);
        await Wait(1);
        Game.Bots.Ask(Me, -1, chest.GlobalPosition);
        await Wait(1);
        Game.Bots.Ask(Me, -1, seed.GlobalPosition);
        double took = await Until(() => chest.Opened, 70);
        Report($"a friend rides the seed to the chest ({took:0}s)", chest.Opened);

        var frog = LevelOne.GetNode<AnimalMount>("SleepyFrog");
        Place(me, frog.GlobalPosition + new Vector3(-4, 0.5f, 0));
        await Wait(0.5);
        Input.ActionPress(InputSetup.Magic);
        took = await Until(() => !frog.Asleep, 5);
        Input.ActionRelease(InputSetup.Magic);
        Report("the player's light wakes the frog", !frog.Asleep);

        var bridge = LevelOne.GetNode<SwingBridge>("Bridge");
        Place(me, bridge.TongueSpot + new Vector3(3, 0.5f, 2));
        await Wait(0.5);
        Game.Bots.Ask(Me, -1, bridge.GrabPoint);
        took = await Until(() => bridge.Drop < 0.05f, 90);
        Report($"Sumare hauls the bridge up with the tongue ({took:0}s)", bridge.Drop < 0.05f);
        Game.Bots.Ask(Me, -1, bridge.RestEnd);
        took = await Until(() => bridge.Locked, 90);
        Report($"Jaru locks the bridge with a stone ({took:0}s)", bridge.Locked);
    }

    /// <summary>Waits until done or out of time; returns the seconds waited.</summary>
    private async Task<double> Until(Func<bool> done, double seconds)
    {
        double t = 0;
        for (; t < seconds && !done(); t += 0.25) await Wait(0.25);
        return t;
    }
}
