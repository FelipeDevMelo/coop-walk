using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--fix-test" (test course, hosting): replays reported bugs. A following bot facing a precipice,
/// a carried stone released while inside its carrier, and the voice buses after rejoining.
/// </summary>
public partial class RegressionTest : Node
{
    public Game Game { get; set; }

    // Static: survives the scene reload of leaving the session
    private static int _busesBeforeLeaving;

    private bool _started;

    public override void _Process(double delta)
    {
        if (_started || Game.Levels.CurrentId != "test" || Game.Locals.Primary.Target == null) return;
        _started = true;
        _ = Run();
    }

    private async Task Run()
    {
        await Wait(1);
        if (_busesBeforeLeaving > 0)
        {
            Report("voice buses survive rejoining",
                AudioServer.BusCount == _busesBeforeLeaving && AudioServer.GetBusIndex("Mic") >= 0);
            return;
        }

        await BotStopsAtPrecipice();
        await StoneInsideCarrier();

        _busesBeforeLeaving = AudioServer.BusCount;
        Game.Session.LeaveSession();
    }

    private async Task BotStopsAtPrecipice()
    {
        // Two floating platforms with a gap between them, far from the level
        AddPlatform(new Vector3(100, 20, 0));
        AddPlatform(new Vector3(112, 20, 0));
        var leader = Game.Locals.Primary.Target;
        var bot = Game.Roster[leader.Fairy == FairyType.Small ? FairyType.Swift : FairyType.Small];
        Place(leader, new Vector3(112, 20.6f, 0));
        Place(bot, new Vector3(100, 20.6f, 0));
        Input.ActionPress(InputSetup.BotsFollowAll);
        await Wait(0.2);
        Input.ActionRelease(InputSetup.BotsFollowAll);
        await Wait(3);
        Input.ActionPress(InputSetup.BotsWaitAll);
        Report("bot stops at a precipice", bot.GlobalPosition.Y > 20f && bot.GlobalPosition.X > 101f && bot.GlobalPosition.X < 103.6f);
        await Wait(0.2);
        Input.ActionRelease(InputSetup.BotsWaitAll);
    }

    private async Task StoneInsideCarrier()
    {
        var small = Game.Roster[FairyType.Small];
        var stone = Game.Carry.Objects[0];
        Place(small, new Vector3(100, 20.6f, 0));
        await Wait(0.5);
        stone.AddCarrier(small);
        stone.GlobalPosition = small.GlobalPosition + new Vector3(0.2f, stone.Size / 2, 0);
        var before = small.GlobalPosition;
        stone.RemoveCarrier(small);
        await Wait(0.5);
        bool stayed = small.GlobalPosition.DistanceTo(before) < 0.2f && small.GetCollisionExceptions().Contains(stone);
        Place(small, new Vector3(97.5f, 20.6f, 0));
        await Wait(0.3);
        Report("stone dropped inside a fairy", stayed && !small.GetCollisionExceptions().Contains(stone));
    }

    private void AddPlatform(Vector3 position)
    {
        var body = new StaticBody3D { Position = position };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(7, 1, 7) } });
        Game.Levels.Current.AddChild(body);
    }

    private async Task Wait(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, processInPhysics: true), SceneTreeTimer.SignalName.Timeout);

    private static void Place(FairyCharacter fairy, Vector3 position)
    {
        fairy.GlobalPosition = position;
        fairy.Velocity = Vector3.Zero;
    }

    private static void Report(string what, bool ok) => GD.Print($"Fix test: {what} {(ok ? "ok" : "FAILED")}");
}
