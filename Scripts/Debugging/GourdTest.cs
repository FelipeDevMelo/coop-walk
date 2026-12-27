using Godot;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--gourd-test" (mandacaru level, hosting as Heavy): the valley's gourd, broken the way a player does it,
/// through the crosshair and the buttons: Jaru's stone, then the frog's tongue. And the frog waits where she leaves it.
/// </summary>
public partial class GourdTest : LevelOneTest
{
    protected override string Label => "Gourd test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy == FairyType.Heavy;

    protected override async Task Run()
    {
        var gourd = Get<Gourd>("Gourd");
        await Wait(1.5);

        await ThrowAt(gourd.GrabPoint, "StonePond", new Vector2(0, 1), 9);
        Report("Jaru's stone breaks it", gourd.Broken);
        gourd.Broken = false;

        var frog = Get<AnimalMount>("SleepyFrog");
        frog.Asleep = false;
        await Become(FairyType.Small);
        await Wait(0.5);
        Place(Me, frog.GlobalPosition + Vector3.Up * 0.3f);
        await Wait(0.3);
        await Tap(InputSetup.Magic);
        await Wait(0.3);
        Report("Sumare rides the frog", Me.Riding >= 0);

        foreach (float far in new[] { 7f, 14f })
        {
            var at = gourd.GrabPoint;
            Place(Me, Terrain.On(at.X, at.Z + far) + Vector3.Up * 0.3f);
            await Wait(0.5);
            await LookAt(at);
            Report($"the crosshair lands on it from {far} m", Game.Locals.Primary.AimPoint.DistanceTo(at) < 0.8f);
            await Tap(InputSetup.Throw);
            await Wait(0.4);
            Report("the tongue sticks", Me.MagicActive && !gourd.Broken);
            Input.ActionPress(InputSetup.Grab);
            await Until(() => gourd.Broken, 3);
            Input.ActionRelease(InputSetup.Grab);
            await Wait(0.2);
            Report("pulling breaks it, and the tongue lets go", gourd.Broken && !Me.MagicActive);
            gourd.Broken = false;
            await Wait(1.5);
        }
        await WalkingBack(gourd);
        await Waiting(frog);
        GetTree().Quit();
    }

    /// <summary>With the tongue stuck she still walks, and stepping back pulls like the button does.</summary>
    private async Task WalkingBack(Gourd gourd)
    {
        var at = gourd.GrabPoint;
        Place(Me, Terrain.On(at.X, at.Z + 9) + Vector3.Up * 0.3f);
        await Wait(0.5);
        await LookAt(at);
        await Tap(InputSetup.Throw);
        await Wait(0.8);
        Report("caught, the gourd leans toward her", Me.MagicActive && gourd.Tip > 0.1f && !gourd.Broken);
        var from = Me.GlobalPosition;
        Input.ActionPress(InputSetup.MoveLeft);
        await Wait(0.5);
        Input.ActionRelease(InputSetup.MoveLeft);
        Report("she walks with the tongue stuck", Me.MagicActive && !gourd.Broken && Me.GlobalPosition.DistanceTo(from) > 1f);
        Input.ActionPress(InputSetup.MoveBack);
        await Until(() => gourd.Broken, 3);
        Input.ActionRelease(InputSetup.MoveBack);
        Report("walking back pulls it until it breaks", gourd.Broken);
    }

    private async Task Waiting(AnimalMount frog)
    {
        var home = frog.Rest;
        await Wait(0.5);
        await Tap(InputSetup.Magic);
        var left = Me.GlobalPosition;
        await Wait(3);
        Report("the frog stays where she gets off", Me.Riding < 0 && frog.GlobalPosition.DistanceTo(left) < 1.8f && frog.GlobalPosition.DistanceTo(home) > 5);

        // Left up on the chest's pillar, it comes down to her
        await Tap(InputSetup.Magic);
        var top = Get<TreasureChest>("Chest").GlobalPosition;
        Place(Me, top + new Vector3(-1.5f, 0.4f, 0));
        await Wait(0.6);
        await Tap(InputSetup.Magic);
        await Wait(1);
        bool up = frog.GlobalPosition.Y > top.Y - 1;
        Place(Me, Terrain.On(top.X - 4.5f, top.Z) + Vector3.Up * 0.4f);
        await Wait(2.5);
        GD.Print($"{Label}: up {up}, frog {frog.GlobalPosition}, she {Me.GlobalPosition}, chest {top}");
        Report("left on a ledge, it hops down to her", up && Me.Riding < 0 && frog.GlobalPosition.DistanceTo(Me.GlobalPosition) < 1.8f);

        // Into the canyon with her: it waits on the last ground it stood on
        await Tap(InputSetup.Magic);
        var edge = Terrain.OnPath(Terrain.CanyonSouth + 5);
        Place(Me, edge + Vector3.Up * 0.4f);
        await Wait(0.5);
        bool rode = Me.Riding >= 0;
        Place(Me, Terrain.OnPath(-108) + Vector3.Up * 40);
        await Until(() => Me.Riding < 0, 6);
        await Wait(2);
        Report("fallen in the canyon, it is back at the edge", rode && Me.Riding < 0 && frog.GlobalPosition.DistanceTo(edge) < 2);
    }

    /// <summary>Turns the camera until the crosshair is on a point (the camera moves as it turns).</summary>
    private async Task LookAt(Vector3 at)
    {
        for (int i = 0; i < 30; i++)
        {
            var to = (at - Game.Locals.Primary.Eye).Normalized();
            Game.Locals.Primary.SetLook(Mathf.Atan2(-to.X, -to.Z), Mathf.Asin(to.Y));
            await Wait(0.05);
        }
    }
}
