using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--cave-test" and "--jars-test" (mandacaru level, hosting as Heavy): the optional loops of Level 1. The cave: down the
/// ledge, the stone, the painting and the hidden chest in Irupe's light, the moth, and up the other end;
/// from the ledge nobody gets across the canyon. The rocks: the wrong jar is empty, the sun's holds the
/// chest, and the way up to it takes Ipe's branch.
/// </summary>
public partial class DetourTest : TestScenario
{
    /// <summary>The half to play: the jars on the rocks, or the cave.</summary>
    public bool Jars { get; init; }

    protected override string Label => Jars ? "Jars test" : "Cave test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy == FairyType.Heavy;

    private FairyCharacter Me => Game.Locals.Primary.Target;
    private T Get<T>(string name) where T : Node => Game.Levels.Current.GetNode<T>(name);
    private static readonly Vector3 Porch = PaintedCave.Porch;

    protected override async Task Run()
    {
        await Wait(1.5);
        if (Jars) await TheJars();
        else
        {
            await NobodyCrosses();
            await TheCave();
        }
        GetTree().Quit();
    }

    /// <summary>The far side of the canyon from the ledge, and the cave past the stone, for each fairy alone.</summary>
    private async Task NobodyCrosses()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            foreach (var other in Game.Roster.All.Where(f => f != Me)) Place(other, Terrain.OnPath(-20 + 3 * (int)other.Fairy) + Vector3.Up * 0.3f);
            bool slipped = false;
            foreach (float x in new[] { -1f, 0f, 1f })
            {
                if (Me.Fairy == FairyType.Heavy) break; // she lifts it
                Place(Me, new Vector3(-45 + x * 1.5f, Porch.Y + 0.3f, -104.4f));
                await Wait(0.8);
                await Fly(new Vector3(-45, Porch.Y, -95), 2.5);
                slipped |= Me.GlobalPosition.Z > -99.5f;
            }
            if (Me.Fairy != FairyType.Heavy) Report($"{Me.Stats.DisplayName} does not slip past the stone", !slipped);

            bool crossed = false;
            foreach (var from in new[] { Porch, new Vector3(-20, Terrain.Height(-20, -100) + 0.2f, -101.5f) })
            {
                Place(Me, from + Vector3.Up * 0.4f);
                await Wait(1.6);
                await Fly(new Vector3(from.X, 12, -122), 5, () => crossed |= Me.GlobalPosition.Z < -118 && Me.GlobalPosition.Y > 8);
            }
            Report($"{Me.Stats.DisplayName} does not cross the canyon from the ledge", !crossed);
            Game.Roster.SwapToNextBot(Game.Locals.Slots[0]);
            await Wait(0.3);
        }
    }

    private async Task TheCave()
    {
        var stone = Get<HeavyObject>("CaveStone");
        var clue = Get<LightClue>("CaveClue");
        var chest = Get<TreasureChest>("CaveChest");
        var lantern = Game.Roster[FairyType.Lantern];

        Place(Me, Terrain.On(1, -95) + Vector3.Up * 0.3f);
        await Wait(0.5);
        bool down = await Walk(12, new(-7, -96.5f), new(-15, -98.8f), new(-19, -101.6f), new(-30, -101.8f), new(-37, -102.2f), new(-41, -104));
        Report("the ledge leads down to the cave", down && Mathf.Abs(Me.GlobalPosition.Y - Porch.Y) < 0.5f);
        Report("the cave's checkpoint counts", Get<Checkpoint>("CheckpointCave").Activated);

        await Walk(4, new Vector2(-45, -104.6f));
        Turn(new Vector3(-45, 0, -90));
        await Wait(0.3);
        Input.ActionPress(InputSetup.Grab);
        await Wait(1);
        bool lifted = stone.IsLifted;
        await Walk(5, new(-48.5f, -104.8f), new(-52, -102.8f));
        Input.ActionRelease(InputSetup.Grab);
        await Wait(0.8);
        Report("Jaru lifts the stone out of the mouth", lifted && stone.GlobalPosition.X < -47.5f && stone.GlobalPosition.Y > Porch.Y);
        await Walk(6, new(-45, -103.5f), new(-45, -99), new(-43.5f, -95));
        Report("and walks in", Me.GlobalPosition.Z > -97 && Mathf.Abs(Me.GlobalPosition.Y - Porch.Y) < 0.5f);
        Report("in the dark there is nothing to see", !clue.Lit && chest.Veiled && !chest.Opened);

        Place(lantern, new Vector3(-45, Porch.Y + 0.3f, -97.5f));
        await Wait(0.3);
        lantern.MagicActive = true;
        await Wait(0.4);
        Report("her light shows the painting and the chest", clue.Lit && !chest.Veiled);
        double took = 0.4;
        for (; took < 8 && lantern.GlobalPosition.Z > -101; took += 0.1)
        {
            lantern.MagicActive = true;
            await Wait(0.1);
        }
        lantern.MagicActive = false;
        Report($"the moth sends her out if she lingers ({took:0.0}s)", took is > 1.2 and < 8 && lantern.GlobalPosition.DistanceTo(Porch) < 4);
        await Walk(4, new Vector2(-42.6f, -94));
        await Wait(0.5);
        Report("the chest in the cave opens", chest.Opened);

        await Walk(6, new(-45, -97), new(-45, -103.5f));
        bool up = await Walk(24, new(-49, -105.1f), new(-54.5f, -105.1f), new(-60, -101.8f), new(-74, -101.2f), new(-77, -98.6f), new(-74, -91), new(-58, -85), new(-42, -83.5f));
        Report("the ledge leads up again and back toward the trail", up);
    }

    private async Task TheJars()
    {
        var chest = Get<TreasureChest>("LajedoChest");
        var branch = Get<GrowBranch>("LajedoBranch");
        var (sun, moon) = (Get<Jar>("JarSun"), Get<Jar>("JarMoon"));
        var swift = Game.Roster[FairyType.Swift];

        Place(Me, Terrain.On(8, -163) + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("a path leads from the trail to the rocks", await Walk(16, new(20, -167), new(36, -167.5f), new(44, -174)));

        await ThrowAt(moon, new Vector2(-1, 0.2f), 20);
        Report("a thrown stone breaks the moon's jar, and it is empty", moon.Broken && chest.Veiled && !sun.Broken);
        await ThrowAt(sun, new Vector2(-1, -0.15f), 17);
        Report("the sun's jar held the chest", sun.Broken && !chest.Veiled && !chest.Opened);

        while (Me.Fairy != FairyType.Lantern)
        {
            Game.Roster.SwapToNextBot(Game.Locals.Slots[0]);
            await Wait(0.2);
        }
        var foot = Lajedo.SunRock + new Vector3(-5.6f, 0.3f, 0);
        Place(Me, foot);
        await Wait(1.8);
        await FlyTo(chest.GlobalPosition, 5);
        Report("the chest is out of reach from the ground", !chest.Opened && Me.GlobalPosition.Y < chest.GlobalPosition.Y - 0.5f);
        Place(swift, foot + new Vector3(-3, 0, 3));
        Place(Me, foot);
        Game.Bots.Ask(Game.Locals.Slots[0].Id, -1, branch.GlobalPosition);
        await Until(() => branch.Solid && swift.Energy > 1.2f, 30);
        var perch = branch.GlobalTransform * new Vector3(0, 0.15f, 1.7f);
        Place(Me, foot);
        await Wait(1.8);
        await FlyTo(perch, 5);
        Report("Irupe lands on Ipe's branch", Me.IsOnFloor() && Me.GlobalPosition.Y > perch.Y - 0.3f);
        await Wait(1.8);
        await FlyTo(chest.GlobalPosition, 6);
        await Wait(0.5);
        Report("then on the rock, and the chest opens", chest.Opened);

        Place(Me, Terrain.On(55, -182) + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("the path comes back to the trail", await Walk(16, new(54.5f, -191), new(43, -195), new(28, -195), new(12, -190), new(-4, -185)));
    }

    /// <summary>With a stone in hand, a full throw from the given side.</summary>
    private async Task ThrowAt(Jar jar, Vector2 side, float run)
    {
        var way = side.Normalized();
        var from = new Vector3(jar.GlobalPosition.X + way.X * (run + 1.5f), 22.4f, jar.GlobalPosition.Z + way.Y * (run + 1.5f));
        var stone = Game.Carry.Objects.Where(o => o.Name.ToString().StartsWith("StoneJars")).OrderBy(o => o.GlobalPosition.DistanceTo(from)).First();
        Place(Me, from);
        stone.GlobalPosition = from - new Vector3(way.X, 0, way.Y) * 1.5f + Vector3.Up * 0.5f;
        stone.Velocity = Vector3.Zero;
        Turn(jar.GlobalPosition);
        await Wait(0.6);
        Input.ActionPress(InputSetup.Grab);
        await Wait(0.8);
        // Look up so that a full throw passes through the jar: rise over run at 24 m/s, falling at 20
        float rise = jar.GlobalPosition.Y + 1 - stone.GlobalPosition.Y, k = 20 * run * run / (2 * 24 * 24);
        float angle = Mathf.Atan((run - Mathf.Sqrt(Mathf.Max(0, run * run - 4 * k * (k + rise)))) / (2 * k));
        var to = jar.GlobalPosition - Me.GlobalPosition;
        Game.Locals.Primary.SetLook(Mathf.Atan2(-to.X, -to.Z), angle - Mathf.DegToRad(35));
        await Wait(0.2);
        await Throw(1.4);
        Input.ActionRelease(InputSetup.Grab);
        await Wait(1.5);
    }

    private void Turn(Vector3 at)
    {
        var to = at - Me.GlobalPosition;
        Game.Locals.Primary.SetLook(Mathf.Atan2(-to.X, -to.Z), 0);
    }

    /// <summary>Walks through the points, never jumping.</summary>
    private async Task<bool> Walk(double seconds, params Vector2[] points)
    {
        Vector2 Off(Vector2 p) => p - new Vector2(Me.GlobalPosition.X, Me.GlobalPosition.Z);
        double left = seconds;
        Input.ActionPress(InputSetup.MoveForward);
        foreach (var p in points)
            while (Off(p).Length() > 0.6f && (left -= 0.03) > 0)
            {
                Turn(new Vector3(p.X, 0, p.Y));
                await Wait(0.03);
            }
        Input.ActionRelease(InputSetup.MoveForward);
        await Wait(0.3);
        if (left <= 0) GD.Print($"{Label}: {Me.Stats.DisplayName} stopped at {Me.GlobalPosition}");
        return left > 0;
    }

    /// <summary>Jumps, holds flight and pushes toward a point the whole time.</summary>
    private async Task Fly(Vector3 at, double seconds, Action each = null)
    {
        Turn(at);
        Input.ActionPress(InputSetup.MoveForward);
        await Tap(InputSetup.Jump);
        await Wait(0.1);
        Input.ActionPress(InputSetup.Jump);
        for (double t = 0; t < seconds; t += 0.05)
        {
            each?.Invoke();
            await Wait(0.05);
        }
        Input.ActionRelease(InputSetup.Jump);
        Input.ActionRelease(InputSetup.MoveForward);
        await Wait(0.3);
    }

    /// <summary>Takes off, rises above the target's height, glides over it and drops.</summary>
    private async Task FlyTo(Vector3 target, double seconds)
    {
        float Far() => new Vector2(target.X - Me.GlobalPosition.X, target.Z - Me.GlobalPosition.Z).Length();
        Turn(target);
        await Tap(InputSetup.Jump);
        await Wait(0.1);
        Input.ActionPress(InputSetup.Jump);
        await Until(() => Me.GlobalPosition.Y > target.Y + 0.15f || Me.Energy < 1f, seconds, 0.02);
        Input.ActionPress(InputSetup.MoveForward);
        await Until(() => { Turn(target); return Far() < 0.35f; }, 2.5, 0.02);
        Input.ActionRelease(InputSetup.MoveForward);
        Input.ActionRelease(InputSetup.Jump);
        await Wait(0.8);
    }

    private async Task Until(Func<bool> done, double seconds, double step = 0.1)
    {
        for (double t = 0; t < seconds && !done(); t += step) await Wait(step);
    }
}
