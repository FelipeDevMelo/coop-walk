using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--heavy-test" (test course, hosting as Heavy): acts out her mechanics in the real physics world
/// by teleporting the fairies to each station and holding input actions, and logs each outcome.
/// </summary>
public partial class HeavyTest : Node
{
    public Game Game { get; set; }

    private bool _started;

    public override void _Process(double delta)
    {
        if (_started || Game.Levels.CurrentId != "test" || Game.Locals.Primary.Target?.Fairy != FairyType.Heavy) return;
        _started = true;
        _ = Run();
    }

    private async Task Run()
    {
        var heavy = Game.Roster[FairyType.Heavy];
        var small = Game.Roster[FairyType.Small];
        await Wait(1);
        Game.Locals.Primary.SetLook(0, -0.35f); // toward -Z, where every station's target is

        // Cling, climb, and let Small land on top
        Place(heavy, new Vector3(-8, 0.1f, 16.9f));
        await Wait(0.3);
        Input.ActionPress(InputSetup.Magic);
        await Wait(0.3);
        float start = heavy.GlobalPosition.Y;
        Input.ActionPress(InputSetup.MoveForward);
        await Wait(1.5);
        Input.ActionRelease(InputSetup.MoveForward);
        Report("cling and climb", heavy.Clinging && heavy.GlobalPosition.Y > start + 1f);
        Place(small, heavy.GlobalPosition + new Vector3(0, heavy.BodyHeight + 0.5f, 0.5f));
        await Wait(1);
        Report("landing on a clinging Heavy", small.IsOnFloor() && small.GlobalPosition.Y > heavy.GlobalPosition.Y + 1f);
        Place(small, new Vector3(0, 0.1f, 8));
        Input.ActionRelease(InputSetup.Magic);
        await Wait(1);
        Report("cling release", !heavy.Clinging && heavy.GlobalPosition.Y < 0.3f);

        // The rope opens the gate and keeps it open for a moment after she drops
        var rope = Game.Levels.Current.GetNode<PullRope>("Rope");
        var gate = Game.Levels.Current.GetNode<Door>("RopeGate");
        Place(heavy, new Vector3(3, 0.1f, 15));
        await Wait(0.3);
        Input.ActionPress(InputSetup.Magic);
        await Wait(2);
        Report("rope opens the gate", heavy.Hanging && gate.Open);
        Input.ActionRelease(InputSetup.Magic);
        await Wait(1);
        bool lingers = !heavy.Hanging && rope.IsActive;
        await Wait(3);
        Report("rope rises slowly", lingers && !rope.IsActive && !gate.Open);

        // Charged throw of a stone at a jar
        Place(heavy, new Vector3(13, 0.1f, 16.2f));
        await Wait(0.3);
        Input.ActionPress(InputSetup.Grab);
        await Wait(1);
        await Throw(0.05);
        Input.ActionRelease(InputSetup.Grab);
        await Wait(1.5);
        Report("thrown stone breaks a jar", Game.Levels.Current.GetNode<Jar>("JarA").Broken);

        // Charged throw of Small at the other jar
        Place(heavy, new Vector3(16, 0.1f, 15.5f));
        Place(small, new Vector3(16, 0.1f, 14.4f));
        await Wait(0.5);
        Input.ActionPress(InputSetup.Grab);
        await Wait(0.5);
        bool held = small.HeldBy == heavy;
        Game.Locals.Primary.SetLook(0, -0.61f); // flat: she is thrown from high up
        await Wait(0.2);
        await Throw(0.05);
        Input.ActionRelease(InputSetup.Grab);
        await Wait(1.5);
        Report("thrown Small breaks a jar",
            held && small.HeldBy == null && !small.Launched && Game.Levels.Current.GetNode<Jar>("JarB").Broken);
    }

    private async Task Throw(double chargeSeconds)
    {
        Input.ActionPress(InputSetup.Throw);
        await Wait(chargeSeconds);
        Input.ActionRelease(InputSetup.Throw);
        await Wait(0.2); // the grab must still be held on the frame the throw is released
    }

    private async Task Wait(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, processInPhysics: true), SceneTreeTimer.SignalName.Timeout);

    private static void Place(FairyCharacter fairy, Vector3 position)
    {
        fairy.GlobalPosition = position;
        fairy.Velocity = Vector3.Zero;
        fairy.Rotation = Vector3.Zero;
    }

    private static void Report(string what, bool ok) => GD.Print($"Heavy test: {what} {(ok ? "ok" : "FAILED")}");
}
