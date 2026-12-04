using Godot;
using System;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// Base of the scripted in-game tests: waits until the session is ready for it, runs once and logs
/// each outcome as "&lt;label&gt;: &lt;what&gt; ok" (or FAILED), which tools/smoke-test.ps1 looks for.
/// Register a new test in <see cref="DebugShortcuts"/>.
/// </summary>
public abstract partial class TestScenario : Node
{
    public Game Game { get; set; }

    /// <summary>The start of every line this test logs.</summary>
    protected abstract string Label { get; }

    /// <summary>Checked every frame until true.</summary>
    protected abstract bool CanStart { get; }

    protected abstract Task Run();

    public override void _Process(double delta)
    {
        if (!CanStart) return;
        SetProcess(false);
        Start();
    }

    private async void Start()
    {
        try { await Run(); }
        catch (Exception e) { GD.PrintErr($"{Label} ERROR: {e}"); }
    }

    protected void Report(string what, bool ok) => GD.Print($"{Label}: {what} {(ok ? "ok" : "FAILED")}");

    protected async Task Wait(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, processInPhysics: true), SceneTreeTimer.SignalName.Timeout);

    protected async Task Tap(string action)
    {
        Input.ActionPress(action);
        await Wait(0.1);
        Input.ActionRelease(action);
    }

    /// <summary>Charges and releases a throw.</summary>
    protected async Task Throw(double chargeSeconds)
    {
        Input.ActionPress(InputSetup.Throw);
        await Wait(chargeSeconds);
        Input.ActionRelease(InputSetup.Throw);
        await Wait(0.2); // the grab must still be held on the frame the throw is released
    }

    protected static void Place(FairyCharacter fairy, Vector3 position, float yaw = 0)
    {
        fairy.GlobalPosition = position;
        fairy.Velocity = Vector3.Zero;
        fairy.Rotation = new Vector3(0, yaw, 0);
    }
}
