using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>What the tests that play Level 1 as a player would (walking, flying, throwing) share.</summary>
public abstract partial class LevelOneTest : TestScenario
{
    protected FairyCharacter Me => Game.Locals.Primary.Target;
    protected T Get<T>(string name) where T : Node => Game.Levels.Current.GetNode<T>(name);

    /// <summary>Swaps until the player is this fairy.</summary>
    protected async Task Become(FairyType fairy)
    {
        while (Me.Fairy != fairy)
        {
            Game.Roster.SwapToNextBot(Game.Locals.Slots[0]);
            await Wait(0.2);
        }
    }

    /// <summary>With a stone in hand, a full throw from the given side.</summary>
    protected Task ThrowAt(Jar jar, string stones, Vector2 side, float run) => ThrowAt(jar.GlobalPosition + Vector3.Up, stones, side, run);

    protected async Task ThrowAt(Vector3 at, string stones, Vector2 side, float run)
    {
        var way = side.Normalized();
        var from = Terrain.On(at.X + way.X * (run + 1.5f), at.Z + way.Y * (run + 1.5f)) + Vector3.Up * 0.4f;
        var stone = Game.Carry.Objects.Where(o => o.Name.ToString().StartsWith(stones)).OrderBy(o => o.GlobalPosition.DistanceTo(from)).First();
        Place(Me, from);
        stone.GlobalPosition = from - new Vector3(way.X, 0, way.Y) * 1.5f + Vector3.Up * 0.5f;
        stone.Velocity = Vector3.Zero;
        Turn(at);
        await Wait(0.6);
        Input.ActionPress(InputSetup.Grab);
        await Wait(0.8);
        // Look up so that a full throw passes through the target: rise over run at 24 m/s, falling at 20
        float rise = at.Y - stone.GlobalPosition.Y, k = 20 * run * run / (2 * 24 * 24);
        float angle = Mathf.Atan((run - Mathf.Sqrt(Mathf.Max(0, run * run - 4 * k * (k + rise)))) / (2 * k));
        var to = at - Me.GlobalPosition;
        Game.Locals.Primary.SetLook(Mathf.Atan2(-to.X, -to.Z), angle - Mathf.DegToRad(35));
        await Wait(0.2);
        await Throw(1.4);
        Input.ActionRelease(InputSetup.Grab);
        await Wait(1.5);
    }

    protected void Turn(Vector3 at)
    {
        var to = at - Me.GlobalPosition;
        Game.Locals.Primary.SetLook(Mathf.Atan2(-to.X, -to.Z), 0);
    }

    /// <summary>Walks through the points, never jumping.</summary>
    protected async Task<bool> Walk(double seconds, params Vector2[] points)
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
    protected async Task Fly(Vector3 at, double seconds, Action each = null)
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
    protected async Task FlyTo(Vector3 target, double seconds)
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

    protected async Task Until(Func<bool> done, double seconds, double step = 0.1)
    {
        for (double t = 0; t < seconds && !done(); t += step) await Wait(step);
    }
}
