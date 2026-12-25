using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--hub-test" (forest level, hosting): checks that Level 1 is joined to the hub (the trail through the
/// root gate has ground under it and comes out on the Mandacaru overlook), then teleports the player's
/// fairy to the sprout on the colossus and back to the Mother Tree, where carrying it plants it.
/// Then the same for the ancient seeds of the two chests off the trail.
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

        foreach (var (bedName, chestName) in new[] { ("CaveSeedBed", "CaveChest"), ("LajedoSeedBed", "LajedoChest") })
        {
            var bed = level.GetNode<SeedBed>(bedName);
            var chest = level.GetNode<TreasureChest>($"Mandacaru/{chestName}");
            await StepInto(fairy, bed);
            bool bare = !bed.Planted;
            chest.Veiled = false;
            fairy.GlobalPosition = chest.GlobalPosition + chest.GlobalBasis.Z * 0.8f + Vector3.Up * 0.2f;
            await Wait(0.5);
            bool waits = chest.Opened && bed.Waiting;
            await StepInto(fairy, bed);
            Report($"{bedName} takes the seed of its chest only", bare && waits && bed.Planted);
        }
    }

    /// <summary>Walks in from the open side, so a root or stone in the way would fail.</summary>
    private async Task StepInto(FairyCharacter fairy, SeedBed bed)
    {
        Place(fairy, bed.GlobalTransform * new Vector3(0, 0.2f, 4), bed.GlobalRotation.Y);
        Game.Locals.Primary.SetLook(bed.GlobalRotation.Y, 0);
        await Wait(0.2);
        Input.ActionPress(InputSetup.MoveForward);
        await Wait(1);
        Input.ActionRelease(InputSetup.MoveForward);
        await Wait(0.3);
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
