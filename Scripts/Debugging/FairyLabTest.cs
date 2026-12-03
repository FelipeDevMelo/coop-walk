using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--lab-test" (a Small, Swift or Lantern lab, hosting as that fairy): acts out her mechanics by
/// teleporting her to the stations and holding input actions, and logs each outcome.
/// </summary>
public partial class FairyLabTest : Node
{
    public Game Game { get; set; }

    private bool _started;

    public override void _Process(double delta)
    {
        var me = Game.Locals.Primary.Target;
        if (_started || me == null || Game.Levels.Current is not FairyLab) return;
        _started = true;
        _ = Game.Levels.CurrentId switch
        {
            "smalllab" => Small(me),
            "swiftlab" => Swift(me),
            _ => Lantern(me),
        };
    }

    private async Task Small(FairyCharacter me)
    {
        await Wait(1);
        Place(me, new Vector3(-12, 0.1f, 9));
        await Wait(0.3);
        await Tap(InputSetup.Magic);
        Report("mounting the frog", me.Riding >= 0);
        await Tap(InputSetup.Jump);
        float top = 0;
        for (int i = 0; i < 20; i++)
        {
            await Wait(0.05);
            top = Mathf.Max(top, me.GlobalPosition.Y);
        }
        Report("frog leap", top > 4.5f);
        await Wait(1);
        await Tap(InputSetup.Magic);
        Report("getting off", me.Riding < 0);

        var gate = Game.Levels.Current.GetNode<Door>("FlowerGate");
        Place(me, new Vector3(15, 0.1f, -1));
        await Wait(0.5);
        Report("caged flower opens the gate", gate.Open);
    }

    private async Task Swift(FairyCharacter me)
    {
        await Wait(1);
        var branch = Game.Levels.Current.GetNode<GrowBranch>("Step0");
        Place(me, new Vector3(-15, 0.1f, 8));
        await Wait(0.3);
        await Aim(branch.GlobalPosition);
        Input.ActionPress(InputSetup.Magic);
        await Wait(1);
        Report("branch grows while held", branch.Solid);
        Input.ActionRelease(InputSetup.Magic);
        await Wait(1);
        Report("branch withers on release", !branch.Solid);

        Place(me, new Vector3(4, 4f, 8));
        me.FaceDirection(Vector3.Forward);
        await Wait(0.1);
        float start = me.GlobalPosition.Z;
        await Tap(InputSetup.Throw);
        await Wait(0.3);
        Report("air dash", start - me.GlobalPosition.Z > 3f);
    }

    private async Task Lantern(FairyCharacter me)
    {
        await Wait(1);
        var level = Game.Levels.Current;
        var chest = level.GetNode<LightChest>("ChestA");
        var clue = level.GetNode<LightClue>("Clue1");

        Place(me, new Vector3(-12, 0.1f, 2));
        Input.ActionPress(InputSetup.Magic);
        await Wait(0.4);
        bool lit = clue.Lit;
        Input.ActionRelease(InputSetup.Magic);
        await Wait(0.2);
        Report("clue shows only in the light", lit && !clue.Lit);

        Place(me, new Vector3(11, 0.1f, 8));
        Input.ActionPress(InputSetup.Magic);
        await Wait(0.4);
        Input.ActionRelease(InputSetup.Magic);
        await Wait(0.2);
        Report("chest stays found", chest.Found);

        me.Energy = me.Stats.MaxEnergy;
        Place(me, new Vector3(14, 0.1f, -22));
        Input.ActionPress(InputSetup.Magic);
        await Wait(2.5);
        Input.ActionRelease(InputSetup.Magic);
        Report("moth catches the light", me.GlobalPosition.Z > 5);
    }

    /// <summary>Turns the camera until its centre ray passes through the target.</summary>
    private async Task Aim(Vector3 target)
    {
        var rig = Game.Locals.Primary;
        for (int i = 0; i < 20; i++)
        {
            var d = (target - rig.Eye).Normalized();
            rig.SetLook(Mathf.Atan2(-d.X, -d.Z), Mathf.Asin(d.Y));
            await Wait(0.05);
        }
    }

    private async Task Tap(string action)
    {
        Input.ActionPress(action);
        await Wait(0.1);
        Input.ActionRelease(action);
    }

    private async Task Wait(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, processInPhysics: true), SceneTreeTimer.SignalName.Timeout);

    private static void Place(FairyCharacter fairy, Vector3 position)
    {
        fairy.GlobalPosition = position;
        fairy.Velocity = Vector3.Zero;
        fairy.Rotation = Vector3.Zero;
    }

    private static void Report(string what, bool ok) => GD.Print($"Lab test: {what} {(ok ? "ok" : "FAILED")}");
}
