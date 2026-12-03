using Godot;
using System;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--caatinga-test" (Caatinga only, hosting as Heavy): checks that the area's Heavy puzzles are
/// physically possible, with the real throws, creeping and rope, and logs each outcome. Other
/// fairies are teleported into place where only their position matters.
/// </summary>
public partial class CaatingaTest : Node
{
    public Game Game { get; set; }

    private bool _started;

    public override void _Process(double delta)
    {
        if (_started || Game.Levels.CurrentId != "caatinga" || Game.Locals.Primary.Target?.Fairy != FairyType.Heavy) return;
        _started = true;
        _ = Run();
    }

    private async Task Run()
    {
        var level = Game.Levels.Current;
        var heavy = Game.Roster[FairyType.Heavy];
        var small = Game.Roster[FairyType.Small];
        var lantern = Game.Roster[FairyType.Lantern];
        await Wait(1);

        // Gate 1: a stone on the plate and another thrown over the screen at the marked jar
        level.GetNode<HeavyObject>("Puzzle1_StoneAndJar/Stone1").GlobalPosition = new Vector3(5, 0.8f, -6);
        var jar = level.GetNode<Jar>("Puzzle1_StoneAndJar/JarA");
        var stone = level.GetNode<HeavyObject>("Puzzle1_StoneAndJar/Stone2");
        await ThrowStoneAt(heavy, stone, jar, new Vector3(-6.5f, 0.1f, 0));
        await Wait(1.5);
        Report("stone and thrown jar open gate 1", level.GetNode<Door>("Puzzle1_StoneAndJar/Gate1").Open);

        // Plateau: Small thrown onto the high plate
        var plateauGate = level.GetNode<Door>("Puzzle2_Climb/PlateauGate");
        var plate = new Vector3(-3.5f, 10, -32.6f);
        await ThrowSmall(heavy, small, new Vector3(3, 3.6f, -32.6f), plate, () => plateauGate.Open);
        Report("thrown Small reaches the plateau plate", plateauGate.Open);

        // Abyss: Small across, then Heavy creeps along the spine wall
        var pitGate = level.GetNode<Door>("Puzzle3_Abyss/PitGate");
        await ThrowSmall(heavy, small, new Vector3(3, 3.6f, -36.8f), new Vector3(3, 3.5f, -54.5f), () => pitGate.Open);
        Report("thrown Small crosses the abyss", pitGate.Open);

        Place(heavy, new Vector3(-6.9f, 3.6f, -37.5f), Mathf.Pi / 2);
        Game.Locals.Primary.SetLook(0, -0.35f);
        await Wait(0.3);
        Input.ActionPress(InputSetup.Magic);
        await Wait(0.3);
        Input.ActionPress(InputSetup.MoveRight); // facing west, her right is north
        for (int i = 0; i < 200 && heavy.GlobalPosition.Z > -53.5f; i++) await Wait(0.1);
        Input.ActionRelease(InputSetup.MoveRight);
        Input.ActionRelease(InputSetup.Magic);
        await Wait(1);
        Report("creeping across the abyss",
            heavy.GlobalPosition.Z < -52.5f && Mathf.Abs(heavy.GlobalPosition.Y - 3.5f) < 0.3f);

        // Final gate: jar, rope, flower and high plate
        var arenaJar = level.GetNode<Jar>("Puzzle4_AllTogether/ArenaJar");
        var arenaStone = level.GetNode<HeavyObject>("Puzzle4_AllTogether/Stone3");
        await ThrowStoneAt(heavy, arenaStone, arenaJar, new Vector3(5, 3.6f, -60.5f));
        Report("thrown stone breaks the arena jar", arenaJar.Broken);
        Place(small, new Vector3(0, 3.6f, -64));
        Place(lantern, new Vector3(6.5f, 11.4f, -60));
        Place(heavy, new Vector3(-5, 3.6f, -67), 0);
        await Wait(0.3);
        Input.ActionPress(InputSetup.Magic);
        await Wait(2);
        var gate2 = level.GetNode<Door>("Puzzle4_AllTogether/Gate2");
        bool opened = gate2.Open;
        Input.ActionRelease(InputSetup.Magic);
        await Wait(5);
        Report("final gate opens and stays open", opened && gate2.Open);

        await CheckFlightReach();
        GetTree().Quit();
    }

    /// <summary>
    /// The heights the others must (not) reach follow from each one's jump plus flight, so measure
    /// it by playing her, and compare with the ledges.
    /// </summary>
    private async Task CheckFlightReach()
    {
        var slot = Game.Locals.Slots[0];
        foreach (var type in new[] { FairyType.Swift, FairyType.Lantern })
        {
            while (slot.Rig.Target?.Fairy != type)
            {
                Game.Roster.SwapToNextBot(slot);
                await Wait(0.3);
            }
            var me = slot.Rig.Target;
            Place(me, new Vector3(type == FairyType.Swift ? -2 : 2, 3.6f, -61));
            await Wait(1.5);
            float floor = me.GlobalPosition.Y, top = floor;
            Input.ActionPress(InputSetup.Jump);
            await Wait(0.15);
            Input.ActionRelease(InputSetup.Jump);
            await Wait(0.15);
            Input.ActionPress(InputSetup.Jump);
            for (int i = 0; i < 80; i++)
            {
                await Wait(0.05);
                top = Mathf.Max(top, me.GlobalPosition.Y);
            }
            Input.ActionRelease(InputSetup.Jump);
            float gain = top - floor;
            GD.Print($"Caatinga test: {me.Stats.DisplayName} rises {gain:0.00} m");
            // Heights above the takeoff: the branch (3.85), branch to high ledge (3.65), the plateau
            // plate from the plateau floor (6.5, out of reach), seed pad to sprout (5.8, out of reach)
            Report($"{me.Stats.DisplayName} flight fits the ledges", gain > 3.95f && gain < 5.5f);
        }
    }

    private async Task ThrowStoneAt(FairyCharacter heavy, HeavyObject stone, Jar jar, Vector3 from)
    {
        // Several aims and charges, as a player would adjust
        foreach (float pitch in new[] { -0.2f, 0f, 0.2f })
        for (float charge = 0.05f; charge < 1f && !jar.Broken; charge += 0.08f)
        {
            Place(heavy, from, 0);
            stone.GlobalPosition = from + new Vector3(0, 0.6f, -1.4f);
            Game.Locals.Primary.SetLook(0, pitch);
            await Wait(0.4);
            Input.ActionPress(InputSetup.Grab);
            await Wait(0.8);
            await Throw(charge * 1.2);
            Input.ActionRelease(InputSetup.Grab);
            await Wait(2);
                if (jar.Broken) GD.Print($"Caatinga test: {jar.Name} hit with pitch {pitch}, charge {charge:0.00}");
        }
    }

    private async Task ThrowSmall(FairyCharacter heavy, FairyCharacter small, Vector3 from, Vector3 target, Func<bool> done)
    {
        foreach (float pitch in new[] { -0.45f, -0.25f, 0f, 0.2f })
            for (float charge = 0.05f; charge < 1f && !done(); charge += 0.08f)
            {
                var flat = new Vector3(target.X - from.X, 0, target.Z - from.Z).Normalized();
                float yaw = Mathf.Atan2(-flat.X, -flat.Z);
                Place(heavy, from, yaw);
                Place(small, from + flat * 1.1f, 0);
                Game.Locals.Primary.SetLook(yaw, pitch);
                await Wait(0.3);
                Input.ActionPress(InputSetup.Grab);
                await Wait(0.3);
                await Throw(charge * 1.2);
                Input.ActionRelease(InputSetup.Grab);
                for (int i = 0; i < 30 && !done(); i++) await Wait(0.1);
                if (done()) GD.Print($"Caatinga test: Small landed with pitch {pitch}, charge {charge:0.00}");
            }
    }

    private async Task Throw(double chargeSeconds)
    {
        Input.ActionPress(InputSetup.Throw);
        await Wait(chargeSeconds);
        Input.ActionRelease(InputSetup.Throw);
        await Wait(0.2);
    }

    private async Task Wait(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, processInPhysics: true), SceneTreeTimer.SignalName.Timeout);

    private static void Place(FairyCharacter fairy, Vector3 position, float yaw = 0)
    {
        fairy.GlobalPosition = position;
        fairy.Velocity = Vector3.Zero;
        fairy.Rotation = new Vector3(0, yaw, 0);
    }

    private static void Report(string what, bool ok) => GD.Print($"Caatinga test: {what} {(ok ? "ok" : "FAILED")}");
}
