using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--hub-test" (forest level, hosting): checks that Level 1 is joined to the hub (the trail through the
/// root gate has ground under it and comes out on the Mandacaru overlook), then teleports the player's
/// fairy to the sprout on the colossus and back to the Mother Tree, where carrying it plants it.
/// </summary>
public partial class HubTest : TestScenario
{
    protected override string Label => "Hub test";
    protected override bool CanStart => Game.Levels.CurrentId == "forest" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var level = Game.Levels.Current;
        var sprout = level.GetNode<Sprout>("Mandacaru/Sprout");
        var spot = level.GetNode<PlantingSpot>("PlantingSpot");
        var fairy = Game.Locals.Primary.Target;
        await Wait(1);

        Report("the root gate leads onto the Level 1 overlook", GroundAcrossGate(fairy));

        fairy.GlobalPosition = spot.GlobalPosition + Vector3.Up * 0.2f;
        await Wait(0.5);
        bool emptyHanded = !spot.Planted;
        fairy.GlobalPosition = sprout.GlobalPosition + Vector3.Up * 0.1f;
        await Wait(1);
        fairy.GlobalPosition = spot.GlobalPosition + Vector3.Up * 0.2f;
        await Wait(0.5);
        Report("planting the sprout", emptyHanded && sprout.IsCollected && spot.Planted);
    }

    /// <summary>Ground within a step of the hub's floor all the way from the gather circle out onto the overlook.</summary>
    private static bool GroundAcrossGate(FairyCharacter fairy)
    {
        var space = fairy.GetWorld3D().DirectSpaceState;
        for (float z = 16; z >= -4; z -= 1)
        {
            var query = PhysicsRayQueryParameters3D.Create(new Vector3(0, 3, z), new Vector3(0, -3, z));
            query.Exclude = new Godot.Collections.Array<Rid> { fairy.GetRid() };
            var hit = space.IntersectRay(query);
            if (hit.Count == 0 || Mathf.Abs(((Vector3)hit["position"]).Y) > 0.6f)
            {
                GD.Print($"Hub test: no level ground at z={z}");
                return false;
            }
        }
        return true;
    }
}
