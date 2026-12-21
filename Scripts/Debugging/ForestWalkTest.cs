using Godot;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--forest-walk-test" (forest, hosting): the world players actually play is the hub with Level 1 attached
/// below it, so the rules of the world (the fall that sends a fairy back to a checkpoint) must hold along the
/// whole trail, not only in the level hosted on its own. A fairy put on the trail has to stay there.
/// </summary>
public partial class ForestWalkTest : TestScenario
{
    protected override string Label => "Forest walk test";
    protected override bool CanStart => Game.Levels.CurrentId == "forest" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var me = Game.Locals.Primary.Target;
        await Wait(1);
        foreach (float z in new[] { -10f, -30f, -60f, -90f, -140f, -180f, -225f })
        {
            var at = Terrain.On(Terrain.PathX(z), z) + new Vector3(0, -MandacaruLevel.HubDrop + 0.3f, 0);
            Place(me, at);
            await Wait(1.5);
            bool stays = me.GlobalPosition.DistanceTo(at) < 2f;
            Report($"a fairy stands on the trail at z {z:0}", stays);
        }

        // The pits still send her back: dropped into the canyon she is at the hub again, not at its bottom
        var level = Game.Levels.Current;
        var canyon = Terrain.On(Terrain.PathX(-109), -109) + new Vector3(0, -MandacaruLevel.HubDrop + 12f, 0);
        Place(me, canyon);
        await Wait(3);
        Report("a fall into the canyon sends her back to the hub", me.GlobalPosition.Y > -5f && me.GlobalPosition.Z > 20f);

        // And the valley's stones lie where they were put, instead of falling and returning every frame
        foreach (var name in new[] { "StonePond", "StoneBridge" })
        {
            var stone = level.GetNode<HeavyObject>($"Mandacaru/{name}");
            Report($"the stone {name} rests on the ground", stone.GlobalPosition.Y > Level.ActiveFallLimit + 1f);
        }
    }
}
