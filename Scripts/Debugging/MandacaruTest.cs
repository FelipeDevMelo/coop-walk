using Godot;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--mandacaru-test" (mandacaru level, hosting): checks that there is ground under the trail up to the
/// colossus, that a fairy can stand on its crown, and that reaching the sprout there collects it.
/// </summary>
public partial class MandacaruTest : TestScenario
{
    protected override string Label => "Mandacaru test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var sprout = Game.Levels.Current.GetNode<Sprout>("Sprout");
        var fairy = Game.Locals.Primary.Target;
        await Wait(1);

        var space = fairy.GetWorld3D().DirectSpaceState;
        bool ground = true;
        for (float z = 4; z > -240; z -= 2)
        {
            var at = new Vector3(Terrain.PathX(z), 60, z);
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(at, at + Vector3.Down * 62));
            if (hit.Count == 0 && (z > Terrain.CanyonSouth || z < Terrain.CanyonNorth))
            {
                GD.Print($"{Label}: no ground at z={z}");
                ground = false;
            }
        }
        Report("ground along the trail", ground);

        Place(fairy, sprout.GlobalPosition + new Vector3(0, 0.3f, 5));
        await Wait(1.5);
        bool stands = fairy.IsOnFloor() && Mathf.Abs(fairy.GlobalPosition.Y - sprout.GlobalPosition.Y) < 0.6f;
        Report("standing on the crown", stands && !sprout.IsCollected);
        Place(fairy, sprout.GlobalPosition + Vector3.Up * 0.2f);
        await Wait(1);
        Report("sprout collected on the crown", sprout.IsCollected);
    }
}
