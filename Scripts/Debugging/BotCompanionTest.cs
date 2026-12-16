using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--bots-test" (hosting as Swift, three bots): one player and three bot companions.
/// On the Caatinga the player only watches puzzle 1: the bots must take their time, then open the gate
/// on their own; then the player asks for help with single elements further on.
/// In the Heavy lab the player asks for help with ropes, jars and a bot, and pulls at the boulder.
/// </summary>
public partial class BotCompanionTest : TestScenario
{
    protected override string Label => "Bots test";
    protected override bool CanStart => Game.Levels.CurrentId switch
    {
        "caatinga" or "heavylab" => Game.Locals.Primary.Target?.Fairy == FairyType.Swift,
        "mandacaru" => Game.Locals.Primary.Target?.Fairy == FairyType.Lantern,
        _ => false,
    };

    private long Me => Game.Locals.Slots[0].Id;
    private Node Level => Game.Levels.Current;

    protected override async Task Run()
    {
        await Wait(1.5);
        if (Game.Levels.CurrentId == "caatinga") await Caatinga();
        else if (Game.Levels.CurrentId == "mandacaru") await Mandacaru();
        else await HeavyLab();
        GetTree().Quit();
    }

    private async Task Caatinga()
    {
        var me = Game.Locals.Primary.Target;
        var gate = Level.GetNode<Door>("Puzzle1_StoneAndJar/Gate1");
        var plate = Level.GetNode<PressurePlate>("Puzzle1_StoneAndJar/Plate1");
        var jars = new[] { "JarA", "JarB", "JarC" }.Select(n => Level.GetNode<Jar>($"Puzzle1_StoneAndJar/{n}")).ToArray();

        // Everyone comes along to the first puzzle; the player just stands and watches
        await Tap(InputSetup.BotsFollowAll);
        Place(me, new Vector3(2, 0.1f, -3));
        await Wait(12);
        Report("bots take their time", !gate.Open && !jars.Any(j => j.Broken) && !plate.IsActive);

        double took = await Until(() => gate.Open, 200);
        GD.Print($"Bots test: gate 1 after {12 + took:0} s, jars broken: " +
                 string.Join(", ", jars.Where(j => j.Broken).Select(j => j.Name)));
        Report("bots open gate 1 on their own", gate.Open);

        // The others stay behind; the player teleports ahead and asks for help with single elements
        await Tap(InputSetup.BotsWaitAll);

        // The arena: Small is asked to pollinate the caged flower
        var small = Game.Roster[FairyType.Small];
        var flower = Level.GetNode<FlowerSwitch>("Puzzle4_AllTogether/CagedFlower");
        Place(me, new Vector3(-2, 3.7f, -61));
        Place(small, new Vector3(-1, 3.7f, -59));
        await Wait(1);
        Game.Bots.Ask(Me, -1, flower.GlobalPosition);
        await Until(() => flower.On, 30);
        Report("asked Small pollinates the caged flower", flower.On);

        // The abyss: Lantern is asked to light the hidden bridge
        var lantern = Game.Roster[FairyType.Lantern];
        var step = Level.GetNode<HiddenPlatform>("Puzzle3_Abyss/Step1");
        Place(me, new Vector3(2, 3.7f, -35));
        Place(lantern, new Vector3(-2, 3.7f, -33));
        await Wait(1);
        Game.Bots.Ask(Me, -1, step.GlobalPosition);
        await Until(() => step.Revealed, 30);
        Report("asked Lantern reveals the hidden bridge", step.Revealed);

        // The plateau: Heavy is asked to get Small onto the high plate
        var heavy = Game.Roster[FairyType.Heavy];
        var ledge = Level.GetNode<PressurePlate>("Puzzle2_Climb/LedgePlate");
        var plateau = Level.GetNode<Door>("Puzzle2_Climb/PlateauGate");
        Place(me, new Vector3(4, 3.7f, -29));
        Place(heavy, new Vector3(3, 3.7f, -30));
        Place(small, new Vector3(1, 3.7f, -29));
        await Wait(1);
        Game.Bots.Ask(Me, -1, ledge.GlobalPosition);
        await Until(() => plateau.Open, 60);
        Report("asked Heavy throws Small onto the ledge plate", plateau.Open);

        // The arena, now playing Heavy: Swift grows the branch, Lantern hops onto it and up to the high plate
        var slot = Game.Locals.Slots[0];
        while (slot.Rig.Target?.Fairy != FairyType.Heavy)
        {
            Game.Roster.SwapToNextBot(slot);
            await Wait(0.3);
        }
        me = slot.Rig.Target;
        var swift = Game.Roster[FairyType.Swift];
        var branch = Level.GetNode<GrowBranch>("Puzzle4_AllTogether/Branch");
        var high = Level.GetNode<PressurePlate>("Puzzle4_AllTogether/HighPlate");
        Place(me, new Vector3(1, 3.7f, -61));
        Place(swift, new Vector3(2, 3.7f, -58));
        Place(lantern, new Vector3(3, 3.7f, -62));
        await Wait(1);
        Game.Bots.Ask(Me, -1, branch.GlobalPosition);
        await Until(() => branch.Solid, 30);
        Report("asked Swift grows the branch", branch.Solid);
        Game.Bots.Ask(Me, -1, high.GlobalPosition);
        await Until(() => high.IsActive, 45);
        Report("asked Lantern flies onto the high plate by the branch", high.IsActive);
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
        var chest = Level.GetNode<TreasureChest>("Chest");
        var seed = Level.GetNode<GrowPlant>("ChestSeed");
        Place(me, seed.GlobalPosition + new Vector3(-5, 0.5f, 3));
        foreach (var fairy in Game.Roster.All.Where(f => f.IsBot))
            Place(fairy, Levels.Mandacaru.Terrain.OnPath(-42 + (int)fairy.Fairy * 1.5f) + Vector3.Up * 0.5f);
        await Wait(1);
        Game.Bots.Ask(Me, -1, chest.GlobalPosition);
        await Wait(1);
        Game.Bots.Ask(Me, -1, seed.GlobalPosition);
        double took = await Until(() => chest.Opened, 70);
        Report($"a friend rides the seed to the chest ({took:0}s)", chest.Opened);

        var frog = Level.GetNode<AnimalMount>("SleepyFrog");
        Place(me, frog.GlobalPosition + new Vector3(-4, 0.5f, 0));
        await Wait(0.5);
        Input.ActionPress(InputSetup.Magic);
        took = await Until(() => !frog.Asleep, 5);
        Input.ActionRelease(InputSetup.Magic);
        Report("the player's light wakes the frog", !frog.Asleep);

        var bridge = Level.GetNode<SwingBridge>("Bridge");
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
