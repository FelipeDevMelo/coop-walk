using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// On the far shelf, past the bridge: a very old, nearly dry mandacaru. Cared for by all four, it gives the
/// fruit that makes Jaru's spines grow, and the cliff cannot be climbed without them. Jaru's stone breaks the
/// gourd over its root; watered, it blooms; from Ipe's branch Irupe's light brings the moth to the flower;
/// the fruit falls among thorns, and Sumare fetches it for Jaru.
/// </summary>
public static class OldMandacaru
{
    public static readonly Vector2 Center = new(-45, -127);
    public static readonly Vector3 Foot = new(Center.X, Terrain.FarShelf, Center.Y);
    // From Foot. A flight rises 4.2 m: the branch is one up, and from it the trunk's top is still too high
    private const float Tall = 8.6f, Thick = 1.35f, BranchTop = 3.7f;
    private static readonly Vector3 Bloom = new(2.7f, 7.4f, 1.1f), GourdAt = new(-3.3f, 4.6f, 0.9f), Thorns = new(4.4f, 0, -0.9f);

    public static bool Occupies(float x, float z) => new Vector2(x, z).DistanceTo(Center) < 17;

    public static void Build(Node level, ForestKit kit)
    {
        var skin = Organic.Paint("8A7A58", "6F8F3F");
        var bark = Organic.Bark();
        Blocks.Solid(level, "OldTrunk", Foot + Vector3.Up * (Tall / 2 - 1), new CylinderShape3D { Radius = Thick, Height = Tall + 2 });
        level.AddChild(new MeshInstance3D { Position = Foot + Vector3.Up * (Tall / 2 - 1), Mesh = Colossus.Ribbed(Thick * 1.25f, Thick, Tall + 2), MaterialOverride = skin });
        Organic.Add(level, Organic.Shell(0.9f, y => Thick * 0.97f * Mathf.Sqrt(Mathf.Max(0, 1 - y * y / 0.81f)), 0.05f, 1f), skin, Foot + Vector3.Up * (Tall - 0.02f));
        void Limb(float from, float to, float seed, params Vector3[] points) => Organic.Add(level, Organic.Limb(points, from, to, seed, 12), skin, Foot);
        Limb(0.75f, 0.5f, 1, new(0.6f, 3.9f, 0.2f), new(1.9f, 4.1f, 0.2f), new(2.6f, 4.9f, 0.6f), new(2.75f, 6.2f, 1f), Bloom + Vector3.Down * 0.05f);
        Limb(0.7f, 0.42f, 2, new(-0.6f, 4.8f, 0), new(-1.9f, 5.2f, 0.3f), new(-2.6f, 6.2f, 0.7f), new(-3.1f, 7.6f, 0.9f), new(-3.3f, 8.2f, 0.9f));
        Limb(0.6f, 0.4f, 3, new(0, 5.4f, -0.8f), new(0.2f, 5.7f, -2), new(0.4f, 6.8f, -2.6f), new(0.3f, 8.9f, -2.7f));
        // Roots laid bare by the drought, reaching for water
        for (int i = 0; i < 7; i++)
        {
            var way = Vector3.Right.Rotated(Vector3.Up, i * 0.9f + 1.9f);
            var side = way.Cross(Vector3.Up) * (i % 2 == 0 ? 0.6f : -0.6f);
            Organic.Add(level, Organic.Limb(new[] { way * 0.9f + Vector3.Up * 0.7f, way * 2 + Vector3.Up * 0.12f, way * 3.2f + side, way * 4.6f + side * 0.3f + Vector3.Down * 0.35f }, 0.42f, 0.12f, i), bark, Foot);
        }

        const float size = 1.7f;
        level.AddChild(new HangingGourd { Name = "OldGourd", Size = size, Cord = 8f - GourdAt.Y - size, ReturnsStone = true, Position = Foot + GourdAt });
        level.AddChild(new NightFlower { Name = "OldFlower", Water = "../OldGourd", Position = Foot + Bloom });
        level.AddChild(new LightMoth { Name = "FlowerMoth", Flower = "../OldFlower", Speed = 3f, Position = Foot + new Vector3(0.3f, 10.2f, -4.5f) });
        level.AddChild(new SpineFruit { Name = "SpineFruit", Flower = "../OldFlower", Position = Foot + Thorns + Vector3.Up * 0.55f });
        var way45 = new Vector3(1, 0, 1).Normalized();
        var branch = new Vector3(2.4f, 0.3f, 2.6f);
        level.AddChild(new GrowBranch
        {
            Name = "OldBranch", Size = branch, Rotation = new Vector3(0, Mathf.Pi / 4, 0), Position = Foot + way45 * (Thick + 0.08f) + Vector3.Up * (BranchTop - branch.Y / 2),
        });
        BuildThorns(level, Organic.Paint("8A7058", "9A8468"));

        foreach (var (name, x, z) in new[] { ("StoneOldA", 7.5f, 6f), ("StoneOldB", -8f, 6.5f) })
            level.AddChild(new HeavyObject { Name = name, DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = Foot + new Vector3(x, 0.8f, z) });

        // Moonlight enough to see what hangs where, from the bridge
        level.AddChild(new OmniLight3D { Position = Foot + new Vector3(6f, 7f, 7.5f), LightColor = new Color("E4D8FF"), LightEnergy = 7f, OmniRange = 22f });

        // The way there from the bridge
        Blocks.Beacon(level, Terrain.On(11.5f, -120.8f), 3f);
        Blocks.Beacon(level, Terrain.On(-12, -128.5f), 3f);
        Blocks.Beacon(level, Foot + new Vector3(12.5f, 0, -3.5f), 3f);
        var random = new RandomNumberGenerator { Seed = 53 };
        for (int i = 0; i < 34; i++)
        {
            float a = i * 2.4f, r = random.RandfRange(6.8f, 14f);
            var at = Terrain.On(Center.X + Mathf.Cos(a) * r, Center.Y + Mathf.Sin(a) * r);
            if (at.Z > Terrain.CanyonNorth - 1 || Detours.Distance(at.X, at.Z) < 2) continue;
            kit.Place(level, i % 5 == 0 ? "rock" : "grass_tuft", at, a, random.RandfRange(0.5f, 1.2f));
        }
    }

    /// <summary>A tangle of dry thorns with a gap that only Sumare fits through, open to the east.</summary>
    private static void BuildThorns(Node level, Material bark)
    {
        var at = Foot + Thorns;
        Blocks.Den(level, "Thorns", at);
        var pale = new StandardMaterial3D { AlbedoColor = new Color("D8C79A") };
        var spike = new CylinderMesh { TopRadius = 0, BottomRadius = 0.07f, Height = 0.55f, RadialSegments = 5, Rings = 0 };
        for (int i = 0; i < 17; i++)
        {
            // Hoops over the den, each turned a little; those across the mouth start above it
            float yaw = i * Mathf.Pi / 17, wide = 1.95f + 0.2f * Mathf.Sin(i * 2.1f), top = 2.35f + 0.25f * Mathf.Sin(i * 1.3f);
            var points = new Vector3[9];
            for (int k = 0; k < 9; k++)
            {
                float a = Mathf.Pi * k / 8;
                points[k] = new Vector3(Mathf.Cos(a) * wide, Mathf.Sin(a) * top - 0.1f, 0.3f * Mathf.Sin(a * 3 + i)).Rotated(Vector3.Up, yaw);
                bool mouth = points[k].X > 1 && Mathf.Abs(points[k].Z) < 1;
                if (mouth && points[k].Y < 1.55f) points[k] += new Vector3(0, 0, points[k].Z >= 0 ? 1 : -1) * (1.25f - Mathf.Abs(points[k].Z));
                if (k is > 0 and < 8 && !(mouth && points[k].Y < 1.6f))
                {
                    var out_ = points[k].Normalized();
                    level.AddChild(new MeshInstance3D { Mesh = spike, MaterialOverride = pale, Position = at + points[k] + out_ * 0.3f, Quaternion = new Quaternion(Vector3.Up, out_) });
                }
            }
            Organic.Add(level, Organic.Limb(points, 0.2f, 0.15f, i, 7), bark, at);
        }
        var mark = WoodSign.Mark(FairyType.Small, 0.5f);
        mark.Position = at + new Vector3(2.5f, 1.9f, 0);
        mark.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
        level.AddChild(mark);
    }
}
