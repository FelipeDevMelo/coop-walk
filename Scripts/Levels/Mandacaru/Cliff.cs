using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The cliff up to the plateau, twelve metres no fairy climbs alone. Two plates on its edge, both
/// marked by a light seen from below, raise a climb of giant roots out of the ground for good:
/// - Jaru throws Sumare up, high and hard: she lands on the plateau and walks to a plate;
/// - Jaru clings to the spiny wall, Irupe lands on her head to recharge, then on the branch Ipe holds
///   above, then on the plateau: the other plate.
/// Each leg is one flight with about half a metre to spare, and skipping one is out of reach (the
/// cliff test checks both).
/// </summary>
public static class Cliff
{
    public const float StairX = 8f;
    private const float StairWidth = 9f, StairLength = 21.6f;
    private const float Z = Terrain.CliffZ;
    private const float Shelf = Terrain.FarShelf, Top = Terrain.FarShelf + Terrain.PlateauHeight + 0.05f;

    // Above the shelf. A flight (jump included) rises 4.2 m; Jaru's head is 2.34 m above her feet
    private const float MoundHeight = 0.75f;
    private const float SpinesTop = 6.1f;  // her head gets to 7.3 at most: too low to reach the plateau from
    private const float BranchTop = 8.4f;

    public static readonly Vector3 Mound = new(27.5f, Shelf + MoundHeight, Z + 2.5f);
    public static readonly Vector3 ThrownPlate = new(18.5f, Top, Z - 3.5f);
    public static readonly Vector3 FlownPlate = new(30f, Top, Z - 3.5f);

    /// <summary>Too close to the cliff for anything solid that a flyer could take off from.</summary>
    public static bool Near(float z) => z < Z + 16 && z > Z - 14;

    /// <summary>Whether the dressing must leave a spot free for these pieces.</summary>
    public static bool Occupies(float x, float z) => z < Z + 25 && z > Z - 12 && x > StairX - 9 && x < 36;

    public static void Build(Node level, ForestKit kit)
    {
        var rock = Organic.Rock();
        BuildFace(level, rock);
        Overgrow(level, kit);

        foreach (var (name, at) in new[] { ("CliffPlateThrown", ThrownPlate), ("CliffPlateFlown", FlownPlate) })
        {
            level.AddChild(new PressurePlate { Name = name, Position = at, Size = new Vector3(3f, 0.2f, 3f), Stiff = at == FlownPlate });
            Blocks.Beacon(level, at + new Vector3(2.1f, 0, 1.6f), 3f);
        }
        level.AddChild(new RootStair
        {
            Name = "CliffStair",
            Position = new Vector3(StairX, Shelf, Z + StairLength / 2),
            Size = new Vector3(StairWidth, Terrain.PlateauHeight, StairLength),
            StaysOpen = true,
            Triggers = new Godot.Collections.Array<NodePath> { new NodePath("../CliffPlateThrown"), new NodePath("../CliffPlateFlown") },
        });

        // A worn slab of rock at the foot, one hop up
        Blocks.Solid(level, "CliffMound", new Vector3(Mound.X, Shelf + MoundHeight / 2 - 0.5f, Mound.Z), new Vector3(11, MoundHeight + 1, 5));
        var slab = Organic.Add(level, Organic.Shell(MoundHeight + 0.6f, y => 5.9f - 0.25f * y - 5.9f * Mathf.SmoothStep(MoundHeight + 0.5f, MoundHeight + 0.6f, y), 0.3f, 2f), rock,
            new Vector3(Mound.X, Shelf - 0.6f, Mound.Z));
        slab.Scale = new Vector3(1.05f, 1, 0.5f);
        Blocks.Beacon(level, new Vector3(22.4f, Shelf + MoundHeight, Z + 1), 2.4f);
        level.AddChild(new ClingSurface
        {
            Name = "CliffSpines", Position = new Vector3(25, Shelf + MoundHeight, Z + 0.2f), Size = new Vector3(4, SpinesTop - MoundHeight, 0.5f),
        });
        var branch = new Vector3(2.6f, 0.3f, 2.4f);
        level.AddChild(new GrowBranch
        {
            Name = "CliffBranch", Position = new Vector3(29.6f, Shelf + BranchTop - branch.Y / 2, Z + 0.25f), Size = branch,
        });
    }

    // How far the rock comes forward: it winds across the valley, and is flat only where the puzzle needs it
    private static float Bulge(float x)
    {
        float away = Mathf.SmoothStep(0f, 14f, Mathf.Max(StairX - 6 - x, x - 33));
        return away * (1.6f + 1.1f * Mathf.Sin(x * 0.13f) + 0.7f * Mathf.Sin(x * 0.31f + 1));
    }

    /// <summary>The top edge: level with the plateau, and never lower than the climb is meant to be.</summary>
    private static float Edge(float x) =>
        Mathf.Max(Top, Mathf.Max(Terrain.Height(x, Z - 6.6f) + 0.05f, Terrain.Height(x, Z + 3) + Terrain.PlateauHeight));

    /// <summary>
    /// The terrain only slopes up here, and a slope can be scrambled up: a sheer face of weathered rock,
    /// like the lajedos of the Caatinga, runs across the whole valley instead.
    /// </summary>
    private static void BuildFace(Node level, Material rock)
    {
        const float width = 2.5f, back = 6.6f, bottom = Shelf - 4;
        for (float x = -150 + width / 2; x < 150; x += width)
        {
            float top = Mathf.Max(Edge(x), Mathf.Max(Edge(x - width / 2), Edge(x + width / 2))), depth = back + Bulge(x);
            Blocks.Solid(level, $"CliffFace{(int)((x + 150) / width)}", new Vector3(x, (top + bottom) / 2, Z - back + depth / 2), new Vector3(width, top - bottom, depth));
        }

        // The look: worn layers, cracks and a rounded lip over that collision, then back over the top
        const int face = 22, over = 5;
        const float step = 0.9f;
        int columns = Mathf.RoundToInt(300 / step);
        Vector3 At(int j, int k)
        {
            float x = -150 + k * step, top = Edge(x);
            if (j > face) return new Vector3(x, top + 0.02f, Z + Bulge(x) - 0.75f - (j - face - 1) * (back + Bulge(x)) / over);
            float t = j / (float)face, y = Mathf.Lerp(Shelf - 2.5f, top, t);
            float layers = 0.13f * Mathf.Sin(y * 2.3f + 0.8f * Mathf.Sin(x * 0.21f)) + 0.09f * Mathf.Sin(x * 1.1f + Mathf.Sin(y * 0.7f));
            float crack = 0.35f * Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 0.33f + 0.25f * Mathf.Sin(y * 0.9f))), 14);
            float lip = 0.7f * Mathf.Pow(t, 14);
            return new Vector3(x, y - 0.06f * t, Z + Bulge(x) + 0.03f + layers - crack - lip);
        }
        float Shade(int j, int k)
        {
            float x = -150 + k * step, y = j * 0.65f;
            float crack = Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 0.33f + 0.25f * Mathf.Sin(y * 0.9f))), 14);
            return (0.88f + 0.12f * Mathf.Sin(y * 2.3f + 0.8f * Mathf.Sin(x * 0.21f))) * (1 - 0.45f * crack);
        }
        Organic.Add(level, Organic.Sheet(face + over, columns, At, Shade), rock);
    }

    /// <summary>Moss, straw and pebbles along the edge and the foot, off the spots that matter: looks only.</summary>
    private static void Overgrow(Node level, ForestKit kit)
    {
        var random = new RandomNumberGenerator { Seed = 23 };
        for (float x = -60; x < 90; x += 1.7f)
        {
            float yaw = random.RandfRange(0, Mathf.Tau), size = random.RandfRange(0.8f, 1.5f), at = x + random.RandfRange(-0.6f, 0.6f);
            bool stair = Mathf.Abs(at - StairX) < StairWidth / 2 + 1;
            float edge = Edge(at);
            string model = random.Randf() < 0.5f ? "moss" : "grass_tuft";
            if (!stair) kit.Place(level, model, new Vector3(at, edge, Z + Bulge(at) - random.RandfRange(0.6f, 1.2f)), yaw, size * (model == "moss" ? 1.8f : 1.2f));
            bool busy = stair || at > 21 && at < 34;
            if (!busy) kit.Place(level, random.Randf() < 0.6f ? "rock" : "grass_tuft", Terrain.On(at, Z + Bulge(at) + 0.9f), yaw + 1, size * 0.8f);
        }
    }
}
