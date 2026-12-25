using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The palisade across the plateau and its gate, which takes all four at once:
/// - Sumare squeezes under the bars of a cage and pollinates its flower (it stays so);
/// - Ipe holds a branch halfway up a rock tower, and Irupe flies by it to the plate in the hollow on top;
/// - Jaru hangs on the rope meanwhile.
/// Opened once, the gate stays open.
/// </summary>
public static class Palisade
{
    private const float GateHalf = 4f, GateHeight = 9f;
    private const float Z = Terrain.PalisadeZ;
    private const float Ground = Terrain.FarShelf + Terrain.PlateauHeight;
    private const float TowerHeight = 7.2f, TowerWidth = 4.2f; // a flight rises 4.2 m: one stop on the way
    private const float BranchTop = 3.65f;

    private static Vector3 Yard(float x, float south) => new(Terrain.GateX + x, Ground, Z + south);

    public static readonly Vector3 Rope = Yard(-7, 5), Cage = Yard(-13, 8), Tower = Yard(9.5f, 7);

    /// <summary>Whether the dressing must leave a spot free for these pieces.</summary>
    public static bool Occupies(float x, float z) =>
        Mathf.Abs(z - Z) < 6 || new Vector2(x - Terrain.GateX, z - Z - 6).Length() < 19;

    public static void Build(Node level, ForestKit kit)
    {
        BuildWall(level, kit);
        BuildTower(level);
        BuildCage(level);
        BuildRope(level);
        level.AddChild(new BrambleGate
        {
            Name = "PalisadeGate",
            Position = Yard(0, 0),
            Size = new Vector3(GateHalf * 2 + 0.8f, GateHeight, 1.2f),
            StaysOpen = true,
            Triggers = new Godot.Collections.Array<NodePath>
            {
                new NodePath("../PalisadeRope"), new NodePath("../PalisadeFlower"), new NodePath("../PalisadePlate"),
            },
        });
    }

    /// <summary>A thicket of giant thorns and mandacarus, too dense and too tall to cross.</summary>
    private static void BuildWall(Node level, ForestKit kit)
    {
        var thorn = Organic.Paint("4A342E", "7A5F4C");
        var random = new RandomNumberGenerator { Seed = 19 };
        var shapes = new ArrayMesh[8];
        for (int i = 0; i < shapes.Length; i++)
        {
            float R(float most) => random.RandfRange(-most, most);
            float height = random.RandfRange(8f, 11.5f), curl = random.RandfRange(1.2f, 3f);
            shapes[i] = Organic.Limb(new Vector3[]
            {
                new(0, -1.5f, 0), new(R(0.7f), height * 0.3f, R(0.5f)), new(curl * 0.35f, height * 0.7f, R(0.6f)), new(curl, height, R(0.8f)),
            }, random.RandfRange(0.55f, 0.85f), 0.03f, i, 7);
        }
        for (float x = -150; x < 150; x += 1.15f)
        {
            float at = x + random.RandfRange(-0.35f, 0.35f), size = random.RandfRange(0.75f, 1.05f);
            int shape = random.RandiRange(0, shapes.Length - 1), side = random.Randf() < 0.5f ? 0 : 1;
            float yaw = side * Mathf.Pi + random.RandfRange(-0.7f, 0.7f), z = random.RandfRange(-0.9f, 0.9f);
            bool cactus = random.Randf() < 0.1f;
            if (Mathf.Abs(at - Terrain.GateX) < GateHalf + 0.3f || Mathf.Abs(at - FallenCactus.X) < FallenCactus.GapHalf + 0.2f) continue;
            // Beside the gate they lean away from it, so the way stays clear
            if (Mathf.Abs(at - Terrain.GateX) < GateHalf + 4) yaw = at > Terrain.GateX ? 0 : Mathf.Pi;
            if (cactus && Mathf.Abs(at - Terrain.GateX) > 7) kit.Place(level, "mandacaru", Terrain.On(at, Z), yaw, 5.5f * size);
            else Organic.Add(level, shapes[shape], thorn, Terrain.On(at, Z + z), yaw).Scale = Vector3.One * size;
        }
        // Higher than it looks: nobody flies over, not even from the tower, and not over the gate either
        float left = Terrain.GateX - GateHalf + 150, right = 150 - Terrain.GateX - GateHalf;
        const float y = Ground + 8;
        // West of the gate the fallen cactus lies across it
        const float gapWest = FallenCactus.X - FallenCactus.GapHalf, gapEast = FallenCactus.X + FallenCactus.GapHalf, over = FallenCactus.GapTall;
        Blocks.Solid(level, "PalisadeWest", new Vector3((-150 + gapWest) / 2, y, Z), new Vector3(150 + gapWest, 20, 1.4f));
        Blocks.Solid(level, "PalisadeMiddle", new Vector3((gapEast + left - 150) / 2, y, Z), new Vector3(left - 150 - gapEast, 20, 1.4f));
        Blocks.Solid(level, "PalisadeOverCactus", new Vector3(FallenCactus.X, Ground + (over + 18) / 2, Z), new Vector3(FallenCactus.GapHalf * 2, 18 - over, 1.4f));
        Blocks.Solid(level, "PalisadeEast", new Vector3(150 - right / 2, y, Z), new Vector3(right, 20, 1.4f));
        Blocks.Solid(level, "PalisadeOverGate", Yard(0, 0) + Vector3.Up * (GateHeight + 18) / 2, new Vector3(GateHalf * 2, 18 - GateHeight, 1.4f));
    }

    /// <summary>A termite mound taller than a house, with a hollow near the top open toward the gate: the plate is inside.</summary>
    private static void BuildTower(Node level)
    {
        const float w = TowerWidth, wall = 0.35f, hollow = 2.5f;
        var floor = Tower + Vector3.Up * TowerHeight;
        Blocks.Solid(level, "TowerBase", Tower + Vector3.Up * (TowerHeight / 2 - 1), new Vector3(w, TowerHeight + 2, w));
        Blocks.Solid(level, "TowerNorth", floor + new Vector3(0, hollow / 2, -(w - wall) / 2), new Vector3(w, hollow, wall));
        Blocks.Solid(level, "TowerSouth", floor + new Vector3(0, hollow / 2, (w - wall) / 2), new Vector3(w, hollow, wall));
        Blocks.Solid(level, "TowerEast", floor + new Vector3((w - wall) / 2, hollow / 2, 0), new Vector3(wall, hollow, w));
        Blocks.Solid(level, "TowerRoof", floor + new Vector3(0, hollow + 0.3f, 0), new Vector3(w + 0.1f, 0.6f, w + 0.3f));

        // The foot spreads past the box: too steep to walk up
        var skirt = new Vector3[24];
        for (int i = 0; i < 12; i++)
        {
            var way = Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * i / 12);
            (skirt[i], skirt[i + 12]) = (way * 3.2f + Vector3.Down * 0.5f, way * 2.3f + Vector3.Up * 5);
        }
        var foot = new StaticBody3D { Name = "TowerFoot", Position = Tower };
        foot.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = skirt } });
        level.AddChild(foot);

        // A broad foot narrowing upward, its crown split in spires: the shape termites build
        const float sunk = 1f, tall = TowerHeight + sunk + hollow + 0.9f, mouth = TowerHeight + sunk;
        var clay = Organic.Clay();
        Organic.Add(level, Organic.Shell(tall,
            y => y > tall - 0.05f ? 0 : 2.3f + 1.1f * Mathf.Pow(Mathf.Max(0, 1 - y / tall), 1.6f) - 0.5f * Mathf.SmoothStep(mouth + 1.5f, tall, y), 0.3f, 1.3f,
            (y, a) => y > mouth - 0.05f && y < mouth + hollow - 0.25f - 0.9f * Mathf.Pow((a - Mathf.Pi) / 0.8f, 2) && Mathf.Abs(a - Mathf.Pi) < 0.8f),
            clay, Tower + Vector3.Down * sunk);
        Organic.Add(level, new CylinderMesh { TopRadius = 1.85f, BottomRadius = 1.85f, Height = 0.2f, RadialSegments = 24 }, clay, floor + Vector3.Down * 0.1f);
        foreach (var (x, z, spire) in new[] { (0.5f, 0.2f, 3.4f), (-0.7f, 0.9f, 2.1f), (-0.3f, -1.1f, 2.6f), (1.2f, -0.7f, 1.7f) })
            Organic.Add(level, Organic.Shell(spire, y => 1.15f * Mathf.Pow(Mathf.Max(0, 1 - y / spire), 0.8f), 0.12f, x * 5), clay, floor + new Vector3(x, hollow + 0.35f, z));
        // Small mounds grown around its foot
        foreach (var (x, z, size) in new[] { (4.1f, 1.8f, 0.34f), (3f, -3.2f, 0.24f), (1.4f, 4.1f, 0.2f) })
            Organic.Add(level, Organic.Shell(tall * size, y => 1.3f * Mathf.Pow(Mathf.Max(0, 1 - y / (tall * size)), 0.7f), 0.16f, x), clay, Tower + new Vector3(x, -0.4f, z));

        level.AddChild(new PressurePlate { Name = "PalisadePlate", Stiff = true, Position = floor, Size = new Vector3(2.4f, 0.2f, 2.4f) });
        level.AddChild(new OmniLight3D { Position = floor + new Vector3(-0.8f, 1.8f, 0), LightColor = new Color("FFD36B"), LightEnergy = 2f, OmniRange = 6f });

        var branch = new Vector3(2.4f, 0.3f, 2.8f);
        level.AddChild(new GrowBranch
        {
            Name = "PalisadeBranch",
            Position = Tower + new Vector3(-w / 2 - 0.35f, BranchTop - branch.Y / 2, 0),
            Rotation = new Vector3(0, -Mathf.Pi / 2, 0),
            Size = branch,
        });
    }

    /// <summary>A hollow stump whose only way in is a mouth 1.25 m high on its south side: only Sumare fits.</summary>
    private static void BuildCage(Node level)
    {
        const float half = 1.5f, height = 2.6f, gap = 1.25f, wall = 0.25f;
        Blocks.Solid(level, "StumpNorth", Cage + new Vector3(0, height / 2, -half), new Vector3(half * 2 + wall, height, wall));
        Blocks.Solid(level, "StumpWest", Cage + new Vector3(-half, height / 2, 0), new Vector3(wall, height, half * 2));
        Blocks.Solid(level, "StumpEast", Cage + new Vector3(half, height / 2, 0), new Vector3(wall, height, half * 2));
        Blocks.Solid(level, "StumpSouth", Cage + new Vector3(0, (height + gap) / 2, half), new Vector3(half * 2 + wall, height - gap, wall));
        Blocks.Solid(level, "StumpRoof", Cage + new Vector3(0, height + wall / 2, 0), new Vector3(half * 2 + 0.5f, wall, half * 2 + 0.5f));

        var bark = Organic.Bark();
        const float tall = 3.4f;
        Organic.Add(level, Organic.Shell(tall, y => 1.85f + 0.55f * Mathf.Exp(-y * 1.6f), 0.14f, 4f,
            (y, a) => Mathf.Abs(a - Mathf.Pi / 2) < 0.95f - 0.25f * y && y < gap + 0.1f ||          // the mouth
                      y > 2.75f + 0.5f * Mathf.Sin(a * 5) * Mathf.Sin(a * 2 + 1)), bark, Cage);    // the broken top
        Organic.Add(level, new CylinderMesh { TopRadius = 1.75f, BottomRadius = 1.75f, Height = 0.2f, RadialSegments = 20 }, bark, Cage + Vector3.Up * height);
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Pi / 2 + (i + 0.9f) * Mathf.Tau / 7.8f; // roots all around but in front of the mouth
            var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var side = way.Cross(Vector3.Up) * (i % 2 == 0 ? 0.6f : -0.6f);
            Organic.Add(level, Organic.Limb(new[] { way * 1.7f + Vector3.Up * 1.1f, way * 2.3f + Vector3.Up * 0.35f, way * 3.1f + side + Vector3.Up * 0.12f, way * 4.2f + side * 2.2f + Vector3.Down * 0.3f }, 0.4f, 0.1f, i), bark, Cage);
        }
        Blocks.Beacon(level, Cage + new Vector3(2.6f, 0, 2.2f), 2.4f);
        level.AddChild(new FlowerSwitch { Name = "PalisadeFlower", Position = Cage + Vector3.Up * 0.6f });
    }

    /// <summary>The rope hangs from a crooked dead tree leaning over.</summary>
    private static void BuildRope(Node level)
    {
        var bark = Organic.Bark();
        Blocks.Solid(level, "RopeTrunk", Rope + new Vector3(-2.7f, 2.2f, 0), new Vector3(0.8f, 4.4f, 0.8f));
        Organic.Add(level, Organic.Limb(new Vector3[]
        {
            new(-2.6f, -0.6f, 0.1f), new(-2.9f, 1.6f, -0.1f), new(-2.4f, 3.6f, 0.1f), new(-1.2f, 4.7f, 0), new(0, 4.45f, 0), new(0.9f, 4.7f, -0.2f),
        }, 0.5f, 0.12f, 3), bark, Rope);
        Organic.Add(level, Organic.Limb(new Vector3[] { new(-2.5f, 3.4f, 0), new(-3.3f, 4.5f, 0.3f), new(-3.2f, 5.6f, 0.1f), new(-3.9f, 6.4f, 0.4f) }, 0.26f, 0.03f, 5), bark, Rope);
        Blocks.Beacon(level, Rope + new Vector3(1.9f, 0, -1.6f), 2.4f);
        level.AddChild(new PullRope { Name = "PalisadeRope", Position = Rope });
    }
}
