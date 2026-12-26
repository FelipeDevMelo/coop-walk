using Godot;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--gourd-test" (mandacaru level, hosting as Heavy): the valley's gourd, broken the way a player does it,
/// through the crosshair and the buttons: Jaru's stone, then the frog's tongue.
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
        GetTree().Quit();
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
