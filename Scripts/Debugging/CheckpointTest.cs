using Godot;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--checkpoint-test" (forest, hosting): reaches the first checkpoint and walks back to the spawn.
/// A client joining afterwards can then only learn about the checkpoint from the host.
/// </summary>
public partial class CheckpointTest : TestScenario
{
    protected override string Label => "Checkpoint test";
    protected override bool CanStart => Game.Levels.CurrentId == "forest" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var level = Game.Levels.Current;
        var checkpoint = level.FindChildren("*", "", true, false).OfType<Checkpoint>().OrderBy(c => c.Order).First();
        var fairy = Game.Locals.Primary.Target;
        // Level 1's checkpoints wait for its bridge to be locked
        foreach (var bridge in level.FindChildren("*", "", true, false).OfType<SwingBridge>()) bridge.Locked = true;
        await Wait(1);

        Place(fairy, checkpoint.GlobalPosition + Vector3.Up * 0.2f);
        await Wait(0.5);
        bool reached = checkpoint.Activated;
        Place(fairy, level.SpawnPoint + Vector3.Up * 0.2f);
        Report("reached and left", reached);
    }
}
