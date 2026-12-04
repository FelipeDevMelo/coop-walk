using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--hub-test" (forest level, hosting): teleports the player's fairy to the Caatinga sprout and then
/// to the Mother Tree, to check that carrying the sprout home plants it.
/// </summary>
public partial class HubTest : TestScenario
{
    protected override string Label => "Hub test";
    protected override bool CanStart => Game.Levels.CurrentId == "forest" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var level = Game.Levels.Current;
        var sprout = level.GetNode<Sprout>("Caatinga/Finale_Sprout/Sprout");
        var spot = level.GetNode<PlantingSpot>("PlantingSpot");
        var fairy = Game.Locals.Primary.Target;
        await Wait(1);

        fairy.GlobalPosition = spot.GlobalPosition + Vector3.Up * 0.2f;
        await Wait(0.5);
        bool emptyHanded = !spot.Planted;

        fairy.GlobalPosition = sprout.GlobalPosition + Vector3.Up * 0.1f;
        await Wait(0.5);
        fairy.GlobalPosition = spot.GlobalPosition + Vector3.Up * 0.2f;
        await Wait(0.5);
        Report("planting the sprout", emptyHanded && sprout.IsCollected && spot.Planted);
    }
}
