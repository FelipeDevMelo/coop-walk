using Godot;
using CoopWalk.Levels.Art;
using System.Linq;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The climb's first puzzle, for Irupe and Sumare: past a landing the thorns are withered. Out on a broken
/// cactus there is an ovenbird's clay nest with a flower inside, where only Sumare fits, and the way there is
/// a row of water lily pads that only exist in Irupe's light. The pads touch: the test is the light, not the jump
/// (and bots do not jump gaps). The flower brings the steps back for good.
/// </summary>
public static class Nest
{
    /// <summary>The missing steps. Too many for any flight, even from the nest's roof.</summary>
    public const int FirstMissing = 12, LastMissing = 23;

    private const int Pads = 4;
    private const float Way = 1.6f; // everything lies on a line running west from the landing, at this z
    private const float PadSize = 2.6f, PadRise = 0.6f, LandingRadius = 2.8f, StumpRadius = 4.2f;

    /// <summary>From the colossus' foot: the landing beside the last good step, and the top of the broken cactus.</summary>
    public static readonly Vector3 Landing = new(-15.4f, Climb.StepTop(FirstMissing - 1).Y, Way);
    public static readonly Vector3 Stump = Landing + new Vector3(-LandingRadius - Pads * PadSize - StumpRadius + 0.3f, (Pads + 1) * PadRise, 0);

    private static readonly Vector3 Home = Stump + Vector3.Left * 1.5f;

    /// <summary>The top of pad i, counted from the landing.</summary>
    public static Vector3 Pad(int i) =>
        Landing + new Vector3(-LandingRadius + 0.15f - PadSize / 2 - i * PadSize, (i + 1) * PadRise, 0);

    public static void Build(Node level, Vector3 foot)
    {
        var wood = Climb.Material();
        BuildLanding(level, foot, wood);
        for (int i = 0; i < Pads; i++)
            level.AddChild(new HiddenPlatform
            {
                Name = $"LilyPad{i}", Round = true, Size = new Vector3(PadSize, 0.3f, PadSize), Position = foot + Pad(i) + Vector3.Down * 0.15f,
            });
        BuildNest(level, foot);
        level.AddChild(new FlowerSwitch { Name = "NestFlower", Position = foot + Home + Vector3.Up * 0.6f });

        var steps = ThornSteps.Create("NestSteps", foot, FirstMissing, LastMissing, Climb.Ramp().Concat(Crossing()).ToArray());
        steps.Triggers = new() { "../NestFlower" };
        level.AddChild(steps);
    }

    /// <summary>The way over the pads on the bots' map: they stop at the edge while there is nothing to stand on.</summary>
    private static Vector3[] Crossing()
    {
        var side = Vector3.Back * 1.1f;
        Vector3 from = Landing + Vector3.Left * (LandingRadius - 1), to = Stump + Vector3.Right * (StumpRadius - 1);
        return Climb.Strip(from + side, from - side, to - side, to + side);
    }

    /// <summary>A burl grown out of the trunk beside the steps, held up by two limbs.</summary>
    private static void BuildLanding(Node level, Vector3 foot, Material wood)
    {
        const float thick = 1f;
        Blocks.Solid(level, "Landing", foot + Landing + Vector3.Down * thick / 2, new CylinderShape3D { Radius = LandingRadius, Height = thick });
        Organic.Add(level, Organic.Shell(thick, y => y > thick - 0.02f ? 0 : LandingRadius - 0.1f - 0.9f * Mathf.Pow(1 - y / thick, 2), 0.1f, 3f), wood, foot + Landing + Vector3.Down * thick);
        foreach (int side in new[] { -1, 1 })
            Organic.Add(level, Organic.Limb(new Vector3[]
            {
                new(8.5f, -5.5f, side * 1.5f), new(5.5f, -4.6f, side * 1.9f), new(2.2f, -2.6f, side * 1.5f), new(0.2f, -0.7f, side * 0.8f),
            }, 0.8f, 0.55f, side * 2), wood, foot + Landing);

        var mark = WoodSign.Mark(FairyType.Lantern, 0.6f); // the way on is hers to show
        mark.Position = foot + Landing + new Vector3(-1.9f, 1.3f, 1.9f);
        level.AddChild(mark);
        Blocks.Beacon(level, foot + Landing + new Vector3(-1.4f, 0, 2f), 2.6f);
    }

    /// <summary>An old cactus broken off at the height of a house, and on it the ovenbird's nest.</summary>
    private static void BuildNest(Node level, Vector3 foot)
    {
        float height = Stump.Y + 2;
        var skin = Organic.Paint("3D3A22", "6F8F3F");
        Blocks.Solid(level, "NestStump", foot + Stump + Vector3.Down * height / 2, new CylinderShape3D { Radius = StumpRadius - 0.1f, Height = height });
        level.AddChild(new MeshInstance3D
        {
            Position = foot + Stump + Vector3.Down * height / 2, Mesh = Colossus.Ribbed(StumpRadius * 0.85f, StumpRadius + 0.25f, height), MaterialOverride = skin,
        });
        Organic.Add(level, Organic.Shell(0.5f, y => y > 0.48f ? 0 : StumpRadius - 0.15f, 0.1f, 5f), Climb.Material(), foot + Stump + Vector3.Down * 0.5f);

        // Thick clay walls, a roof, and a mouth toward the landing that only Sumare fits through
        const float half = 1.4f, tall = 2f, gap = 1.25f, wall = 0.3f;
        var at = foot + Home;
        Blocks.Solid(level, "NestWest", at + new Vector3(-half, tall / 2, 0), new Vector3(wall, tall, half * 2 + wall));
        Blocks.Solid(level, "NestNorth", at + new Vector3(0, tall / 2, -half), new Vector3(half * 2, tall, wall));
        Blocks.Solid(level, "NestSouth", at + new Vector3(0, tall / 2, half), new Vector3(half * 2, tall, wall));
        Blocks.Solid(level, "NestFront", at + new Vector3(half, (tall + gap) / 2, 0), new Vector3(wall, tall - gap, half * 2 + wall));
        Blocks.Solid(level, "NestRoof", at + new Vector3(0, tall + 0.2f, 0), new Vector3(half * 2 + 0.3f, 0.4f, half * 2 + 0.3f));
        const float dome = 2.9f;
        Organic.Add(level, Organic.Shell(dome, y => 2.05f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(y / dome, 2.6f))), 0.1f, 7f,
            (y, a) => Mathf.Abs(Mathf.Wrap(a, -Mathf.Pi, Mathf.Pi)) < 0.62f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(y / (gap + 0.15f), 3)))), Organic.Clay(), at);
        Blocks.Beacon(level, foot + Stump + new Vector3(1.2f, 0, 3f), 2.4f);
    }
}
