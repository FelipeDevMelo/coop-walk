using Godot;
using CoopWalk.Levels.Art;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The shape of the way up the colossus: where every thorn step is, how it looks, the vines that hold them
/// and the ramp that stands for them on the bots' map. All relative to the colossus' foot.
/// </summary>
public static class Climb
{
    public const float TrunkRadius = 8.5f;
    private const float StepRise = 0.75f;
    public const float StepRadius = TrunkRadius + 2.3f;
    private const float StepSpacing = 1.75f / StepRadius; // radians between steps

    /// <summary>What is walked on under each thorn: along the radius, up, along the climb.</summary>
    public static readonly Vector3 StepSize = new(5.4f, 0.6f, 2.5f);

    /// <summary>The last step is level with the crown.</summary>
    public static readonly int StepCount = Mathf.RoundToInt(Colossus.CrownHeight / StepRise);

    /// <summary>Step i's middle (its top face).</summary>
    public static Vector3 StepTop(int i) => Along(i, 0, 0);

    /// <summary>A step's axes: X points away from the trunk.</summary>
    public static Basis StepBasis(float i) => new(Vector3.Up, -StepAngle(i));

    private static float StepAngle(float i) => Mathf.Pi / 2 - (StepCount - 1 - i) * StepSpacing;

    /// <summary>A point beside or under the climb, at a step or between two.</summary>
    public static Vector3 Along(float step, float away, float down) =>
        new(Mathf.Cos(StepAngle(step)) * (StepRadius + away), (step + 1) * StepRise - down, Mathf.Sin(StepAngle(step)) * (StepRadius + away));

    public static StandardMaterial3D Material() => Organic.Paint("7D6347", "A5845A");

    /// <summary>One thorn, origin at the middle of its top: from inside the trunk outward, flat where it is walked on, the tip curling up past the edge.</summary>
    public static MeshInstance3D Thorn(Node parent, int i, Material material)
    {
        var random = new RandomNumberGenerator { Seed = (ulong)(42 + i) };
        float thick = random.RandfRange(0.46f, 0.58f), skew = random.RandfRange(-0.3f, 0.3f), reach = random.RandfRange(3.3f, 4.2f), curl = random.RandfRange(0.1f, 1.3f);
        var points = new Vector3[]
        {
            new(-3.4f, -thick - 0.35f, 0), new(-1.8f, -thick, skew * 0.3f), new(0, -thick + 0.02f, -skew * 0.3f),
            new(1.7f, -thick * 0.85f, skew * 0.5f), new(2.8f, -thick * 0.7f, skew), new(reach, curl - 0.35f, skew * 1.8f),
        };
        var thorn = Organic.Add(parent, Organic.Limb(points, thick * 1.1f, 0.04f, i * 1.7f, 10, taper: 5), material, yaw: random.RandfRange(-0.05f, 0.05f));
        thorn.Scale = new Vector3(1, 1, 1.9f);
        return thorn;
    }

    /// <summary>The vines the thorns grow from: along the trunk, under the middle and along the outer edge. Both ends go back into the trunk.</summary>
    public static void Vines(Node parent, float from, float to, Material material)
    {
        (float Away, float Down, float Thick)[] vines = { (-2.1f, 0.75f, 0.75f), (-0.3f, 1.35f, 0.6f), (1.5f, 1.05f, 0.5f), (2.4f, 0.7f, 0.42f) };
        for (int v = 0; v < vines.Length; v++)
        {
            var (away, down, thick) = vines[v];
            var points = new List<Vector3> { Along(from - 1.5f, -3.5f, 1.6f) };
            for (float i = from; i <= to; i += 2)
                points.Add(Along(i, away + 0.4f * Mathf.Sin(i * 0.45f + v * 2), down + 0.2f * Mathf.Sin(i * 0.6f + v)));
            points.Add(Along(to + 1.5f, -3.5f, 2f));
            Organic.Add(parent, Organic.Limb(points.ToArray(), thick, thick * 0.6f, v * 2.3f, 9), material);
        }
    }

    /// <summary>
    /// The climb as a smooth ramp, for the bots' map: each step is too high for it, but bots hop up what
    /// blocks them. Triangles, clockwise from above.
    /// </summary>
    public static IEnumerable<Vector3> Ramp()
    {
        const float half = 1.9f;
        // Just over the edge of every step, or the steps themselves would cut it up
        Vector3 At(int i, float away) => Along(i - 0.5f, away, -0.55f);
        return Enumerable.Range(-1, StepCount + 1).SelectMany(i => Strip(At(i, half), At(i, -half), At(i + 1, -half), At(i + 1, half)));
    }

    /// <summary>A walkable quad: near left, near right, far right, far left of whoever walks it.</summary>
    public static Vector3[] Strip(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => new[] { a, d, c, a, c, b };
}
