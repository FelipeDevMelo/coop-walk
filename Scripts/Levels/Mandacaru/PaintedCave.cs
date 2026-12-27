using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// A detour before the bridge: a ledge winds down the near wall of the canyon to a cave closed by a stone
/// only Jaru lifts, and up again farther west. Inside it is dark: Irupe's light shows the paintings, one
/// of them the jar to break at the <see cref="Lajedo"/>, and the hidden chest, but it also wakes a moth.
/// A chimney leads on up to the <see cref="CaveLoft"/>.
/// The far side is no nearer from down here, so the bridge is still the only way over.
/// </summary>
public static class PaintedCave
{
    private const float Rim = Terrain.CanyonSouth + 1;  // where the ground breaks off
    private const float Floor = -7f;                    // well above the fall limit
    private const float MouthX = -45f, Radius = 5.6f, Tall = 5.6f, MouthTall = 2.7f, Column = 0.975f;
    private const float East = -14f, West = -79f;       // the ends of the ledge

    public static readonly Vector3 Middle = new(MouthX, Floor, Rim + Radius - 0.2f);
    /// <summary>The wide part of the ledge, in front of the mouth: room to put the stone down and still walk by.</summary>
    public static readonly Vector3 Porch = new(MouthX + 5.5f, Floor, Rim - 3.4f);

    /// <summary>The terrain's quads left out so the mouth can be there.</summary>
    public static bool Cuts(int gx, int gz) => gz == (int)Rim - 2 && gx >= -52 && gx < -38 || CaveLoft.Cuts(gx, gz);

    public static bool Occupies(float x, float z) => z < Rim + 13 && z > Terrain.CanyonNorth && x > West - 3 && x < East + 3;

    public static void Build(Node level, ForestKit kit, Material earth)
    {
        var rock = Organic.Rock();
        Shaped(level, "CaveLedge", Ledge(), rock, Vector3.Zero);
        Shaped(level, "CaveFace", Face(), earth, Vector3.Zero);
        // One domed room; the shell is its own collision, so the walls are where they look
        Shaped(level, "CaveRoom", Organic.Shell(Tall, y => Radius * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(y / Tall, 2.6f))), 0.18f, 3f,
            (y, a) => y < MouthTall && Mathf.Abs(a - Mathf.Pi * 1.5f) < 0.17f || CaveLoft.Opens(y)), rock, Middle);
        Blocks.Solid(level, "CaveFloor", Middle + Vector3.Down * 0.5f, new Vector3(Radius * 2 + 1, 1, Radius * 2 + 0.4f));
        Organic.Add(level, new CylinderMesh { TopRadius = Radius, BottomRadius = Radius, Height = 0.2f, RadialSegments = 28 }, Organic.Clay(), Middle + Vector3.Down * 0.09f);

        level.AddChild(new HeavyObject { Name = "CaveStone", DisplayName = "Stone", Weight = 3, Size = 2.6f, Position = new Vector3(MouthX, Floor + 1.35f, Rim - 2f) });

        // The story on the wall, left to right, with the clue in the middle
        foreach (var (name, painting, angle, height, width) in new[]
        {
            ("CavePeople", "people", 0.72f, 1.8f, 2.1f), ("CaveClue", "sunjar", Mathf.Pi / 2, 1.95f, 3.3f), ("CaveDeer", "deer", 2.42f, 1.8f, 2.1f),
        })
        {
            var way = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            level.AddChild(new LightClue
            {
                Name = name, Painting = painting, Width = width,
                Position = Middle + way * (Radius - 1.5f) + Vector3.Up * height,
                Rotation = new Vector3(0, Mathf.Atan2(-way.X, -way.Z), 0),
            });
        }
        level.AddChild(new TreasureChest { Name = "CaveChest", Relic = true, Painting = "people", Veiled = true, Position = Middle + new Vector3(3.3f, 0, 0.6f), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) });
        level.AddChild(new LightMoth { Name = "CaveMoth", Position = Middle + new Vector3(-2.6f, 3.4f, 1.8f), Den = 7.5f, Roof = 3f, Speed = 1.9f });

        CaveLoft.Build(level);

        // Seen from the trail: a stone painted with the way down to the cave, which leads off to the right like the
        // real one, and a light where the ledge starts, another over the mouth
        var sign = Terrain.On(-11, -91.6f);
        ForestKit.Solidify(kit.Place(level, "rock", sign, 0.6f, 2.2f));
        RockArt.Paint(level, "descent", sign + new Vector3(2.4f, 1.7f, 0.3f), Mathf.Pi / 2, 1.9f, RockArt.Ochre);
        Blocks.Beacon(level, Terrain.On(-12, -97.5f), 3f);
        Blocks.Beacon(level, new Vector3(MouthX - 3.6f, Floor, Rim - 1.6f), 2.6f);
        Blocks.Beacon(level, Terrain.On(-79, -96.5f), 3f);
    }

    /// <summary>A piece whose own surface is its collision.</summary>
    public static void Shaped(Node level, string name, ArrayMesh mesh, Material material, Vector3 at)
    {
        Organic.Add(level, mesh, material, at);
        var shape = mesh.CreateTrimeshShape();
        shape.BackfaceCollision = true;
        Blocks.Solid(level, name, at, shape);
    }

    /// <summary>The height of the ledge: level with the ground at both ends, down to the cave between them.</summary>
    private static float Way(float x)
    {
        float east = Mathf.SmoothStep(MouthX + 7, East - 3, x), west = 1 - Mathf.SmoothStep(West + 3, MouthX - 9, x);
        return Mathf.Lerp(Floor, Terrain.Height(x, Rim) - 0.05f, Mathf.Max(east, west));
    }

    /// <summary>A rough shelf of rock sticking out of the wall: its underside, its lip, then the walkable top.</summary>
    private static ArrayMesh Ledge()
    {
        const float step = 0.8f;
        int columns = Mathf.RoundToInt((East - West) / step);
        Vector3 At(int j, int k)
        {
            float x = East - k * step, y = Way(x);
            float end = Mathf.SmoothStep(0, 3, Mathf.Min(East - x, x - West));
            float wide = (3.5f + 0.5f * Mathf.Sin(x * 0.7f) + 0.3f * Mathf.Sin(x * 1.9f) + 2.9f * (1 - Mathf.SmoothStep(9, 13, Mathf.Abs(x - MouthX)))) * Mathf.Max(end, 0.15f);
            float lump = 0.3f * Mathf.Sin(x * 1.3f + j * 2);
            var (down, reach) = j switch
            {
                0 => (4.2f + lump, -0.3f), 1 => (2.6f + lump, 0.45f), 2 => (1.4f + lump * 0.7f, 0.8f), 3 => (0.55f, 0.98f), 4 => (0.12f, 1f), 5 => (0f, 0.9f), 6 => (0f, 0.45f), _ => (0f, 0f),
            };
            return new Vector3(x, y - down, Rim - reach * wide);
        }
        return Organic.Sheet(7, columns, At, (j, k) => (j >= 4 ? 1f : 0.72f) + 0.08f * Mathf.Sin(k * 1.7f + j));
    }

    /// <summary>The wall of the canyon around the mouth, in place of the terrain's.</summary>
    private static ArrayMesh Face()
    {
        const int below = 14;                                   // rows down to the bottom, then up from the floor
        const float left = -52, right = -38, row = 0.3f;
        const int mouthRows = 9, above = 9;
        // Columns in steps of the mouth's half: two of them are the mouth, the rest share what is left
        const int side = 6, columns = side * 2 + 2;
        float X(int k) => k <= side ? Mathf.Lerp(right, MouthX + Column, k / (float)side) : Mathf.Lerp(MouthX - Column, left, (k - side - 2) / (float)side);
        Vector3 At(int j, int k)
        {
            float x = k == side + 1 ? MouthX : X(k), ground = Terrain.Height(x, Rim);
            float bottom = Terrain.Height(x, Rim - 2);
            float y = j <= below ? Mathf.Lerp(bottom, Floor, j / (float)below)
                : j <= below + mouthRows ? Floor + (j - below) * row
                : Mathf.Lerp(Floor + mouthRows * row, ground, (j - below - mouthRows) / (float)above);
            bool edge = k == 0 || k == columns || j == below + mouthRows + above || j == 0;
            float lump = edge ? 0 : 0.14f * Mathf.Sin(x * 1.7f + y * 0.9f) + 0.1f * Mathf.Sin(y * 2.7f);
            return new Vector3(x, y, Rim - 2 * (ground - y) / (ground - bottom) - (edge ? 0 : 0.2f) - lump);
        }
        return Organic.Sheet(below + mouthRows + above, columns, At, (j, k) => 0.7f + 0.05f * Mathf.Sin(j * 1.1f + Mathf.Sin(k * 0.8f)),
            (j, k) => j >= below && j < below + mouthRows && (k == side || k == side + 1));
    }
}
