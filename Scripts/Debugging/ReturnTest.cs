using Godot;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--return-test" (mandacaru level, hosting as Heavy): the places of Level 1 to come back to once Jaru can cling.
/// The spring and the cave's upper room are closed to everyone before that, whatever they try, and open after.
/// </summary>
public partial class ReturnTest : LevelOneTest
{
    protected override string Label => "Return test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy == FairyType.Heavy;

    private static readonly Vector3 Cave = PaintedCave.Middle;

    private TreasureChest SpringChest => Get<TreasureChest>("SpringChest");
    private static bool InGrove(FairyCharacter f) => f.GlobalPosition.DistanceTo(Spring.Middle) < 10.5f && f.GlobalPosition.Y < 6;

    protected override async Task Run()
    {
        await Wait(1.5);
        await Before();
        Get<SpineFruit>("SpineFruit").Stage = SpineFruit.Stages.Eaten;
        await TheSpring();
        await TheLoft();
        GetTree().Quit();
    }

    private async Task Before()
    {
        Place(Me, Terrain.On(-17, -58) + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("a path leads from the trail to the spring", await Walk(24, new(-4, -53.5f), new(18, -53), new(36, -58), new(46, -67.5f), new(45, -76)));

        bool early = await Clings("SpringSpines");
        Input.ActionRelease(InputSetup.Magic);
        await ClearTheWay();
        bool over = false;
        foreach (var flyer in new[] { FairyType.Swift, FairyType.Lantern })
        {
            await Become(flyer);
            Place(Me, Spring.At(158, 14.5f, 0.3f));
            await Wait(1.8);
            await Fly(Spring.Middle, 5, () => over |= InGrove(Me));
            await Walk(1.5, new Vector2(Spring.At(205, 14).X, Spring.At(205, 14).Z));
            await Walk(1.5, new Vector2(Spring.At(205, 8).X, Spring.At(205, 8).Z));
            over |= InGrove(Me);
        }
        Input.ActionPress(InputSetup.Magic);
        await Wait(0.5);
        bool seen = !SpringChest.Veiled;
        Input.ActionRelease(InputSetup.Magic);
        Report("before the fruit no flyer gets into the grove", !early && !over);
        Report("and no light from outside shows its chest", !seen);

        await Become(FairyType.Small);
        Place(Me, Spring.At(205, 14.5f, 0.3f));
        await Wait(0.4);
        var flower = Spring.At(211, 8.1f);
        await Walk(5, new(Spring.At(205, 10).X, Spring.At(205, 10).Z), new(flower.X, flower.Z));
        Report("Sumare gets in under the arch", InGrove(Me) && Get<FlowerSwitch>("SpringFlower").On);
        Report("but alone she neither opens the gate nor sees the chest", !Get<Door>("SpringGate").Open && SpringChest.Veiled);

        early = await Clings("CaveSpines");
        Input.ActionRelease(InputSetup.Magic);
        await ClearTheWay();
        await Become(FairyType.Lantern);
        Place(Me, Cave + new Vector3(0.6f, 0.3f, 0));
        await Wait(1.8);
        float top = -100;
        await Fly(Cave + Vector3.Right * 0.7f, 4, () => top = Mathf.Max(top, Me.GlobalPosition.Y));
        Report("nor does anyone reach the cave's upper room", !early && top < Cave.Y + 6);
        await FriendInTheAir();
    }

    /// <summary>A friend hovering is no floor: landing on her head gives no second flight.</summary>
    private async Task FriendInTheAir()
    {
        var heavy = Game.Roster[FairyType.Heavy];
        heavy.FollowTarget = null;
        var foot = Spring.At(158, 16);
        Place(heavy, foot + Vector3.Up * 0.2f);
        Place(Me, foot + new Vector3(0, 0.3f, 1.6f));
        await Wait(2);
        foot = heavy.GlobalPosition;
        Turn(foot);
        float top = 0;
        int above = -1, landed = -1;
        Input.ActionPress(InputSetup.Jump);
        for (int i = 0; i < 360; i++)
        {
            if (i < 170) (heavy.GlobalPosition, heavy.Velocity) = (foot + Vector3.Up * 1.4f, Vector3.Zero);
            if (i == 9) Input.ActionRelease(InputSetup.Jump);
            if (i == 14) Input.ActionPress(InputSetup.Jump);
            if (above < 0 && Me.GlobalPosition.Y > heavy.GlobalPosition.Y + heavy.BodyHeight + 0.1f)
            {
                above = i;
                Input.ActionPress(InputSetup.MoveForward);
            }
            if (above > 0 && i == above + 14)
            {
                Input.ActionRelease(InputSetup.MoveForward);
                Input.ActionRelease(InputSetup.Jump);
            }
            if (landed < 0 && above > 0 && i > above + 14 && Me.IsOnFloor())
            {
                landed = i;
                Input.ActionPress(InputSetup.Jump);
            }
            if (landed > 0 && i == landed + 9) Input.ActionRelease(InputSetup.Jump);
            if (landed > 0 && i == landed + 14) Input.ActionPress(InputSetup.Jump);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            top = Mathf.Max(top, Me.GlobalPosition.Y - foot.Y);
        }
        Input.ActionRelease(InputSetup.Jump);
        Report("a friend in the air is no step to fly from", landed is > 0 and < 170 && top < 5);
    }

    private async Task TheSpring()
    {
        var gate = Get<Door>("SpringGate");
        bool holds = await Clings("SpringSpines");
        bool rests = await UpFromHerHead("SpringSpines", Spring.At(135, 11.5f, 7.8f));
        await Walk(3, new Vector2(Spring.At(135, 7).X, Spring.At(135, 7).Z));
        Report("with grown spines, from her head Irupe gets over the ring", holds && rests && InGrove(Me));

        // Alone in there, she can leave again
        Vector3 low = Spring.At(62, 7.9f, 3.2f), high = Spring.At(88, 9.1f, 5.5f);
        Place(Me, Spring.At(62, 5.6f, 0.3f));
        await Wait(1.8);
        await FlyTo(low, 5);
        await Wait(1.8);
        await FlyTo(high, 5);
        await Wait(1.8);
        await FlyTo(Spring.At(88, 11.5f, 7.8f), 5);
        await Walk(2, new Vector2(Spring.At(88, 14.5f).X, Spring.At(88, 14.5f).Z));
        Report("and over the rocks out again", Me.GlobalPosition.DistanceTo(Spring.Middle) > 12);

        Place(Me, Spring.At(170, 6.6f, 0.3f));
        await Wait(0.5);
        Input.ActionPress(InputSetup.Magic);
        await Wait(0.4);
        Report("her light shows the chest", !SpringChest.Veiled);
        Input.ActionRelease(InputSetup.Magic);
        var plate = Get<PressurePlate>("SpringPlate").GlobalPosition;
        await Walk(4, new Vector2(plate.X, plate.Z));
        await Wait(1.5);
        Report("on the plate, after Sumare's flower, she opens the gate", gate.Open);

        await Become(FairyType.Heavy);
        Input.ActionRelease(InputSetup.Magic);
        Place(Me, Spring.At(180, 15.5f, 0.3f));
        await Wait(1.5);
        await Walk(8, new Vector2(Spring.Center.X - 0.7f, Spring.Center.Y));
        await Wait(0.5);
        Report("Jaru walks in and the chest opens", SpringChest.Opened && gate.Open);
        await Walk(6, new Vector2(Spring.At(180, 14.5f).X, Spring.Center.Y));
        Report("the path comes back to the trail", await Walk(20, new(43, -87), new(30, -93), new(14, -95), new(6, -96)));
    }

    private async Task TheLoft()
    {
        var chest = Get<TreasureChest>("LoftChest");
        bool holds = await Clings("CaveSpines");
        bool rests = await UpFromHerHead("CaveSpines", Cave + new Vector3(3.2f, 7.8f, 0));
        await Wait(0.5);
        Report("in the cave she gets up the chimney the same way", holds && rests && Me.GlobalPosition.Y > Cave.Y + 7.5f);
        if (Me.GlobalPosition.Y < Cave.Y + 7.5f) GD.Print($"{Label}: {holds} {rests} me {Me.GlobalPosition - Cave}");
        Report("the chest up there opens", chest.Opened);
        await Walk(3, new Vector2(Cave.X + 1.5f, Cave.Z + 3));
        bool shown = false;
        Input.ActionPress(InputSetup.Magic);
        for (int i = 0; i < 40; i++)
        {
            await Wait(0.1);
            shown |= Get<LightClue>("LoftSpring").Lit && Get<LightClue>("LoftClimb").Lit;
        }
        Input.ActionRelease(InputSetup.Magic);
        Report("her light shows the paintings, and no moth comes up", shown && Me.GlobalPosition.Y > Cave.Y + 7.5f);
        await Walk(3, new Vector2(Cave.X + 0.8f, Cave.Z));
        await Wait(1.5);
        Report("and she drops back into the cave", Mathf.Abs(Me.GlobalPosition.Y - Cave.Y) < 0.6f || Game.Roster[FairyType.Heavy].Clinging && Me.GlobalPosition.Y < Cave.Y + 5);
    }

    /// <summary>The others wait out of the way, on the trail.</summary>
    private async Task ClearTheWay()
    {
        foreach (var fairy in Game.Roster.All)
        {
            fairy.FollowTarget = null;
            if (fairy != Me) Place(fairy, Terrain.OnPath(-20 + 3 * (int)fairy.Fairy) + Vector3.Up * 0.3f);
        }
        await Wait(0.2);
    }

    /// <summary>Jaru walks up to a spiny wall, takes hold and climbs a little.</summary>
    private async Task<bool> Clings(string wall)
    {
        await Become(FairyType.Heavy);
        var spines = Get<ClingSurface>(wall);
        Place(Me, spines.GlobalTransform * new Vector3(0, 0.2f, 1.4f));
        await Wait(0.2);
        Turn(spines.GlobalPosition);
        Input.ActionPress(InputSetup.MoveForward);
        await Wait(0.3);
        Input.ActionPress(InputSetup.Magic);
        await Wait(1.2);
        bool holds = Me.Clinging;
        Input.ActionRelease(InputSetup.MoveForward);
        return holds;
    }

    /// <summary>Irupe rests on her head, then flies on to the ledge.</summary>
    private async Task<bool> UpFromHerHead(string wall, Vector3 ledge)
    {
        var heavy = Game.Roster[FairyType.Heavy];
        await Become(FairyType.Lantern); // Jaru stays where she holds on
        Input.ActionRelease(InputSetup.Magic);
        Place(Me, Get<ClingSurface>(wall).GlobalTransform * new Vector3(0, 0.2f, wall == "CaveSpines" ? 2.9f : 3.6f));
        await Wait(1.8);
        await FlyTo(heavy.GlobalPosition + Vector3.Up * heavy.BodyHeight, 5);
        bool rests = heavy.Clinging && Me.IsOnFloor() && Me.GlobalPosition.Y > heavy.GlobalPosition.Y + 1.5f;
        await Wait(1.8);
        await FlyTo(ledge, 6);
        return rests;
    }
}
