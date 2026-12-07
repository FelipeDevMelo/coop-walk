using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--hub-test" (forest level, hosting): teleports the player's fairy to the Caatinga sprout and then
/// to the Mother Tree, to check that the shortcut home opens and that carrying the sprout there plants it.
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

        var gates = new[] { level.GetNode<Door>("ShortcutGate"), level.GetNode<Door>("ShortcutExit") };
        bool shut = !gates[0].Open && !gates[1].Open;

        fairy.GlobalPosition = sprout.GlobalPosition + Vector3.Up * 0.1f;
        await Wait(0.5);
        await Wait(1.5); // the gates sink
        Report("shortcut home opens with the sprout", shut && gates[0].Open && gates[1].Open && WayIsClear(fairy));
        fairy.GlobalPosition = spot.GlobalPosition + Vector3.Up * 0.2f;
        await Wait(0.5);
        Report("planting the sprout", emptyHanded && sprout.IsCollected && spot.Planted);
    }

    /// <summary>Chest-height rays along the gully, from the arena back to the entrance, with floor below.</summary>
    private static bool WayIsClear(FairyCharacter fairy)
    {
        Vector3[] way =
        {
            new(5, 4.4f, -78), new(11, 4.4f, -78), new(11, 4.4f, -16), new(11, 0.9f, -2),
            new(11, 0.9f, 4), new(5, 0.9f, 4),
        };
        var space = fairy.GetWorld3D().DirectSpaceState;
        bool Hit(Vector3 from, Vector3 to)
        {
            var query = PhysicsRayQueryParameters3D.Create(from, to);
            query.Exclude = new Godot.Collections.Array<Rid> { fairy.GetRid() };
            return space.IntersectRay(query).Count > 0;
        }
        for (int i = 1; i < way.Length; i++)
        {
            if (Hit(way[i - 1], way[i])) return false;
            if (!Hit(way[i], way[i] + Vector3.Down * 1.5f)) return false;
        }
        return true;
    }
}
