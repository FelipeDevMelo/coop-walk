using Godot;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--climb-test" (mandacaru level, hosting): every fairy in turn, played with real input, climbs the
/// stair up the cliff and the thorn steps up the colossus, which the level promises are jumps any
/// fairy can make. Guards the jump and flight tuning: a change that leaves one fairy stuck fails here.
/// </summary>
public partial class ClimbTest : TestScenario
{
    private const double FrameSeconds = 1.0 / 60;

    protected override string Label => "Climb test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var level = Game.Levels.Current;
        var colossus = level.GetNode<Colossus>("Colossus");
        var slot = Game.Locals.Slots[0];
        foreach (string way in new[] { "CliffStair", "NestSteps" }) level.GetNode<Door>(way).Latched = true; // the puzzles have their own tests
        await Wait(5);

        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var me = slot.Rig.Target;
            string name = me.Stats.DisplayName;

            // The stair runs north (-Z) from the far shelf up to the plateau
            Place(me, Terrain.On(Cliff.StairX, -126) + Vector3.Up * 0.3f);
            await Wait(0.5);
            float plateau = Terrain.FarShelf + Terrain.PlateauHeight;
            bool cliff = await ClimbUp(me, 20, _ => Vector3.Forward, () => me.GlobalPosition.Y > plateau - 0.3f);
            Report($"{name} climbs the cliff stair", cliff);

            // The thorn steps wind round the trunk; steer along them, a little in toward the trunk
            var first = colossus.ToGlobal(Climb.StepTop(0));
            var center = colossus.GlobalPosition;
            var radial = (first - center) with { Y = 0 };
            var tangent = Vector3.Up.Cross(radial).Normalized() * -1f; // the way the steps go up
            var start = first - tangent * 2.5f;
            Place(me, Terrain.On(start.X, start.Z) + Vector3.Up * 0.3f);
            await Wait(0.5);
            float crown = colossus.ToGlobal(Climb.StepTop(Climb.StepCount - 1)).Y;
            float radius = radial.Length();
            bool trunk = await ClimbUp(me, 75, at => AlongSteps(at - center, radius),
                () => me.GlobalPosition.Y > crown - 0.3f);
            Report($"{name} climbs the colossus' thorn steps", trunk);

            Game.Roster.SwapToNextBot(slot);
            await Wait(0.5);
        }
    }

    /// <summary>Walks where <paramref name="heading"/> says, hopping whenever on the ground, until done or out of time.</summary>
    private async Task<bool> ClimbUp(FairyCharacter me, double seconds, System.Func<Vector3, Vector3> heading, System.Func<bool> done)
    {
        var rig = Game.Locals.Primary;
        Input.ActionPress(InputSetup.MoveForward);
        double grounded = 0, jumpHeld = 0;
        try
        {
            for (double t = 0; t < seconds; t += FrameSeconds)
            {
                if (done()) return true;
                var d = heading(me.GlobalPosition);
                rig.SetLook(Mathf.Atan2(-d.X, -d.Z), rig.Pitch);
                grounded = me.IsOnFloor() ? grounded + FrameSeconds : 0;
                // Hold the button for a full jump (letting go early cuts it), but let go on landing too, and
                // never in the frame of the next press: the game needs to see the button go up and down
                bool release = jumpHeld > 0 && ((jumpHeld -= FrameSeconds) <= 0 || grounded > 0.05);
                if (release)
                {
                    Input.ActionRelease(InputSetup.Jump);
                    jumpHeld = -FrameSeconds * 2;
                }
                else if (grounded > 0.05 && jumpHeld < 0 && (jumpHeld += FrameSeconds) >= 0) jumpHeld = 0;
                else if (grounded > 0.05 && jumpHeld == 0)
                {
                    Input.ActionPress(InputSetup.Jump);
                    jumpHeld = 0.5;
                }
                await Wait(FrameSeconds);
            }
            GD.Print($"{Label}: {me.Stats.DisplayName} stopped at {me.GlobalPosition}");
            return done();
        }
        finally
        {
            Input.ActionRelease(InputSetup.MoveForward);
            Input.ActionRelease(InputSetup.Jump);
        }
    }

    /// <summary>The direction up the steps from a point relative to the trunk's axis.</summary>
    private static Vector3 AlongSteps(Vector3 at, float radius)
    {
        var flat = at with { Y = 0 };
        var outward = flat.Normalized();
        var up = Vector3.Up.Cross(outward) * -1f;
        return (up + outward * Mathf.Clamp((radius - flat.Length()) * 0.5f, -0.5f, 0.5f)).Normalized();
    }
}
