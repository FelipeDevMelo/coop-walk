using Godot;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--lobby-test" (forest level, hosting or split-screen): teleports the players' fairies into the
/// gathering circle one short of everybody, then all of them, then out again.
/// </summary>
public partial class LobbyTest : Node
{
    public Game Game { get; set; }

    private bool _started;

    public override void _Process(double delta)
    {
        if (_started || Game.Levels.CurrentId != "forest" || Game.Locals.Primary.Target == null) return;
        _started = true;
        _ = Run();
    }

    private async Task Run()
    {
        var level = Game.Levels.Current;
        var circle = level.GetNode<FlowerCircle>("GatherCircle");
        var gate = level.GetNode<Door>("RootGate");
        var players = Game.Roster.All.Where(f => !f.IsBot).ToList();
        var bot = Game.Roster.All.First(f => f.IsBot);
        await Wait(1);

        // A bot in the circle must not stand in for the missing player
        bot.GlobalPosition = circle.GlobalPosition + new Vector3(0, 0.2f, 1.5f);
        for (int i = 0; i < players.Count - 1; i++)
            players[i].GlobalPosition = circle.GlobalPosition + new Vector3(i - 1f, 0.2f, 0);
        await Wait(4);
        GD.Print($"Lobby test: gate waits for every player {(gate.Open ? "FAILED" : "ok")}");

        var last = players[^1];
        last.GlobalPosition = circle.GlobalPosition + new Vector3(1.5f, 0.2f, 0);
        await Wait(4);
        bool opened = gate.Open;
        foreach (var fairy in players) fairy.GlobalPosition = level.SpawnPoint + Vector3.Up * 0.2f;
        await Wait(1);
        GD.Print($"Lobby test: gate opens and stays open {(opened && gate.Open ? "ok" : "FAILED")}");
    }

    private async Task Wait(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, processInPhysics: true), SceneTreeTimer.SignalName.Timeout);
}
