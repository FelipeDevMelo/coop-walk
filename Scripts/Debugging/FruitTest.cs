using Godot;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--fruit-test" (mandacaru level, hosting as Heavy): Jaru cannot cling yet; the old mandacaru's gourd,
/// flower, moth and fruit, each step also tried out of turn or without the friend it needs; then she clings.
/// </summary>
public partial class FruitTest : LevelOneTest
{
    protected override string Label => "Fruit test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy == FairyType.Heavy;

    private static readonly Vector3 Foot = OldMandacaru.Foot;

    protected override async Task Run()
    {
        var gourd = Get<Jar>("OldGourd");
        var flower = Get<NightFlower>("OldFlower");
        var fruit = Get<SpineFruit>("SpineFruit");
        var branch = Get<GrowBranch>("OldBranch");
        var small = Game.Roster[FairyType.Small];
        var swift = Game.Roster[FairyType.Swift];
        var heavy = Game.Roster[FairyType.Heavy];
        await Wait(1.5);

        Report("her spines are too short for the cliff", !await Clings());
        Place(Me, Terrain.On(19, -121) + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("a path leads from the bridge to the old mandacaru", await Walk(20, new(17, -121.5f), new(0, -124), new(-20, -125.5f), new(-34, -127)));

        await ThrowAt(gourd, "StoneOld", new Vector2(-0.4f, 1), 7);
        Report("Jaru's stone breaks the gourd, and it blooms", gourd.Broken && flower.Calls);

        await Become(FairyType.Lantern);
        Vector3 start = Foot + new Vector3(3.6f, 0.3f, 5.6f), perch = branch.GlobalTransform * new Vector3(0, 0.15f, 1.6f);
        Place(Me, start);
        Place(swift, Foot + new Vector3(-1, 0.3f, 9));
        await Wait(1.8);
        Input.ActionPress(InputSetup.Magic);
        await Wait(4.5);
        Input.ActionRelease(InputSetup.Magic);
        Report("from the ground her light does not reach the flower", !flower.Pollinated);
        await Wait(4);
        await Fly(flower.GlobalPosition, 4, () => Input.ActionPress(InputSetup.Magic));
        Input.ActionRelease(InputSetup.Magic);
        Report("nor in one flight", !flower.Pollinated);

        Place(Me, start);
        Game.Bots.Ask(Game.Locals.Slots[0].Id, -1, branch.GlobalPosition);
        await Until(() => branch.Solid && swift.Energy > 2f, 30);
        await Wait(1.5);
        await FlyTo(perch, 5);
        Report("Irupe lands on Ipe's branch", Me.IsOnFloor() && Me.GlobalPosition.Y > perch.Y - 0.3f);
        await Until(() => Me.Energy > 2.8f, 4);
        Input.ActionPress(InputSetup.Magic);
        double lit = 0;
        for (; lit < 6 && !flower.Pollinated; lit += 0.1) await Wait(0.1);
        Input.ActionRelease(InputSetup.Magic);
        Report($"her light brings the moth to the flower ({lit:0.0}s)", flower.Pollinated);
        await Wait(3);
        Report("the fruit falls among the thorns", fruit.Stage == SpineFruit.Stages.Fallen);
        await Wait(1.5);
        if (branch.Solid) await FlyTo(Foot + Vector3.Up * 8.7f, 4);
        Report("the top of the trunk is out of reach", Me.GlobalPosition.Y < Foot.Y + 8.3f);

        Vector3 mouth = fruit.GlobalPosition + Vector3.Right * 4 + Vector3.Down * 0.3f;
        bool others = false;
        foreach (var fairy in new[] { FairyType.Lantern, FairyType.Swift, FairyType.Heavy })
        {
            await Become(fairy);
            foreach (var other in Game.Roster.All.Where(f => f != Me)) Place(other, Foot + new Vector3(3 * (int)other.Fairy - 4, 0.3f, 8.5f)); // out of her way
            Place(Me, mouth);
            await Walk(2, new Vector2(fruit.GlobalPosition.X, fruit.GlobalPosition.Z));
            others |= Me.GlobalPosition.X < fruit.GlobalPosition.X + 1.4f || fruit.Stage != SpineFruit.Stages.Fallen;
        }
        Report("only Sumare fits among the thorns", !others);
        await Become(FairyType.Small);
        Place(heavy, Foot + new Vector3(12, 0.3f, 5));
        Place(Game.Roster[FairyType.Lantern], Foot + new Vector3(-4, 0.3f, 8.5f));
        Place(Me, mouth);
        await Walk(4, new Vector2(fruit.GlobalPosition.X, fruit.GlobalPosition.Z));
        Report("she takes the fruit", fruit.Stage == SpineFruit.Stages.WithSmall && !Game.Levels.SpinesGrown);
        await Walk(8, new(mouth.X, mouth.Z), new(heavy.GlobalPosition.X - 1, heavy.GlobalPosition.Z));
        await Wait(0.5);
        Report("and gives it to Jaru", fruit.Eaten && Game.Levels.SpinesGrown);

        await Become(FairyType.Heavy);
        Report("now she clings to the cliff", await Clings());
        await Until(() => Get<HealingZone>("HealOld").Healed, 2);
        Report("and the land around the old mandacaru heals", Get<HealingZone>("HealOld").Healed);
        GetTree().Quit();
    }

    /// <summary>Walks up to the cliff's spines and holds on.</summary>
    private async Task<bool> Clings()
    {
        var wall = Get<ClingSurface>("CliffSpines");
        Place(Me, wall.GlobalPosition + new Vector3(0, 0.2f, 1.6f));
        Turn(wall.GlobalPosition);
        Input.ActionPress(InputSetup.MoveForward);
        await Wait(0.6);
        Input.ActionPress(InputSetup.Magic);
        await Wait(1.2);
        float up = Me.GlobalPosition.Y - wall.GlobalPosition.Y;
        bool holds = Me.Clinging && up > 0.3f;
        Input.ActionRelease(InputSetup.Magic);
        Input.ActionRelease(InputSetup.MoveForward);
        await Wait(0.5);
        return holds;
    }
}
