using Godot;
using System.Collections.Generic;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// A detour in the valley: a grove still green around a spring, shut in by a ring of woven branches. Its
/// water glitters through them from the start, but only Sumare gets in, under a low arch, and the chest shows
/// only in Irupe's light. Irupe comes over the top from Jaru's head, once Jaru can cling: a place to come back
/// to. The two of them open the gate from inside for the rest.
/// </summary>
public static class Spring
{
    public static readonly Vector2 Center = new(60, -78);
    public static readonly Vector3 Middle = new(Center.X, 0, Center.Y);

    // Over the reach of a flyer from the head of a Jaru standing on a stone (7.75 m), under that of one from a clinging Jaru (8.1 m).
    // Wide enough that no light from outside reaches the chest in the middle (10 m)
    private const float Radius = 11.5f, Tall = 7.8f, Thick = 1.2f, GateTall = 4.6f;
    // Degrees around the ring; 180 faces the trail
    private const int GateAt = 180, ArchAt = 205, SpinesAt = 135;

    public static bool Occupies(float x, float z) => new Vector2(x, z).DistanceTo(Center) < Radius + 5;

    /// <summary>A spot this many degrees around the ring and this far from the middle.</summary>
    public static Vector3 At(float degrees, float away, float y = 0) => Middle + Way(degrees) * away + Vector3.Up * y;

    private static Vector3 Way(float degrees) => new(Mathf.Cos(Mathf.DegToRad(degrees)), 0, Mathf.Sin(Mathf.DegToRad(degrees)));

    private static Vector3 Facing(float degrees) => new(0, Mathf.Atan2(Way(degrees).X, Way(degrees).Z), 0);

    public static void Build(Node level)
    {
        // Its own colors: this one never dried
        var green = new Dictionary<string, (string, string)>
        {
            ["Bark"] = ("5A4032", "6B4530"), ["Foliage"] = ("4C9A48", "4C9A48"), ["Moss"] = ("5E9A3E", "5E9A3E"), ["Rock"] = ("6A7068", "7C8378"),
            ["Petal"] = ("FFF0F6", "FFF6E8"), ["Blossom"] = ("FFB8E0", "FFB8E0"), ["Stem"] = ("8FC070", "8FC070"),
        };
        var kit = new ForestKit(green);
        BuildRing(level);
        BuildGrove(level, kit);

        level.AddChild(new ClingSurface { Name = "SpringSpines", Position = At(SpinesAt, Radius + Thick / 2 + 0.3f), Rotation = Facing(SpinesAt), Size = new Vector3(3, 4.6f, 0.9f) });
        level.AddChild(new FlowerSwitch { Name = "SpringFlower", Position = At(ArchAt + 6, Radius - 3.4f, 0.6f) });
        level.AddChild(new PressurePlate { Name = "SpringPlate", Stiff = true, Position = At(GateAt - 24, Radius - 3.6f), Size = new Vector3(2.4f, 0.2f, 2.4f) });
        level.AddChild(new BrambleGate
        {
            Name = "SpringGate", Position = At(GateAt, Radius), Rotation = Facing(GateAt), Size = new Vector3(4.2f, GateTall, 1), StaysOpen = true,
            Triggers = new() { "../SpringFlower", "../SpringPlate" },
        });
        level.AddChild(new TreasureChest { Name = "SpringChest", Relic = true, Painting = "water", Veiled = true, Position = Middle + Vector3.Up * 0.5f, Rotation = Facing(GateAt) });

        var mark = WoodSign.Mark(FairyType.Small, 0.5f);
        mark.Position = At(ArchAt, Radius + Thick / 2 + 0.55f, Blocks.DenGap + 0.75f);
        mark.Rotation = Facing(ArchAt);
        level.AddChild(mark);
        Blocks.Beacon(level, Terrain.On(-13, -54.5f), 3f);
        Blocks.Beacon(level, At(158, Radius + 3.4f), 3f);
    }

    /// <summary>The branches around the grove, solid from the ground to the rim but for the gate and the arch.</summary>
    private static void BuildRing(Node level)
    {
        var body = new StaticBody3D { Name = "SpringRing", Position = Middle, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        const float sunk = 1f;
        float wide = 2 * (Radius + Thick / 2) * Mathf.Tan(Mathf.DegToRad(5)) + 0.05f;
        for (int a = 5; a < 360; a += 10)
        {
            float from = Mathf.Abs(a - GateAt) < 10 ? GateTall : a == ArchAt ? Blocks.DenGap : -sunk;
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(wide, Tall - from, Thick) }, Position = Way(a) * Radius + Vector3.Up * (Tall + from) / 2, Rotation = Facing(a),
            });
        }
        level.AddChild(body);

        var bark = Organic.Paint("8A6A50", "8A6A50");
        var random = new RandomNumberGenerator { Seed = 83 };
        float R(float most) => random.RandfRange(-most, most);
        // Trunks side by side, crooked, each leaning into the next
        for (float a = 0; a < 360; a += 5.5f)
        {
            float from = Mathf.Abs(a - GateAt) < 12.5f ? GateTall - 0.1f : Mathf.Abs(a - ArchAt) < 6 ? Blocks.DenGap + 0.15f : -0.6f;
            float lean = R(5), top = Tall + random.RandfRange(-0.25f, 0.1f);
            var points = new Vector3[5];
            for (int i = 0; i < 5; i++)
                points[i] = Way(a + lean * i / 4 + (i is 0 or 4 ? 0 : R(1.6f))) * (Radius + (i == 0 ? 0 : R(0.35f))) + Vector3.Up * Mathf.Lerp(from, top, i / 4f);
            Organic.Add(level, Organic.Limb(points, random.RandfRange(0.38f, 0.56f), 0.26f, a, 7), bark, Middle);
        }
        // Long branches woven through them, the low ones ending at the gate and over the arch
        for (int row = 0; row < 9; row++)
        {
            float y = 1f + row * 0.82f;
            bool low = y < GateTall + 0.3f;
            float start = low ? GateAt + (y < 2 ? 32 : 13) : row * 47, sweep = (low ? GateAt + 347 - start : 366) / 3;
            for (int part = 0; part < 3; part++)
            {
                var points = new Vector3[11];
                for (int i = 0; i < points.Length; i++)
                    points[i] = Way(start + sweep * (part + i / 10f)) * (Radius + 0.42f * Mathf.Sin(i * 1.9f + row * 2 + part)) + Vector3.Up * (y + 0.3f * Mathf.Sin(i * 1.1f + row * 1.7f + part * 2));
                Organic.Add(level, Organic.Limb(points, 0.3f, 0.2f, row + part, 6), bark, Middle);
            }
        }
        // Leaves where the water reaches: thick along the rim, a few lower down
        var leaves = new[] { Organic.Paint("3F7A3A", "4C9A48"), Organic.Paint("5A9444", "6BB052") };
        for (int i = 0; i < 64; i++)
        {
            float a = i * 137.5f % 360, size = random.RandfRange(0.7f, 1.25f), side = i % 2 == 0 ? 1 : -1;
            float y = i % 4 == 0 ? random.RandfRange(4.8f, 6.4f) : Tall - 0.5f + R(0.3f);
            if (Mathf.Abs(a - SpinesAt) < 14 && y < 6.5f) continue; // nothing hides the spines
            Organic.Add(level, Organic.Shell(size, h => size * 1.15f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(h / size * 2 - 1, 2))), 0.14f, i), leaves[i % 2], Middle + Way(a) * (Radius + side * 0.5f) + Vector3.Up * (y - size / 2));
        }
    }

    private static void BuildGrove(Node level, ForestKit kit)
    {
        Organic.Add(level, new CylinderMesh { TopRadius = Radius, BottomRadius = Radius, Height = 0.1f, RadialSegments = 36 }, Organic.Paint("4F7F3C", "5E9A45"), Middle);
        level.AddChild(new MeshInstance3D
        {
            Name = "SpringWater", Position = Middle + Vector3.Up * 0.1f,
            Mesh = new CylinderMesh { TopRadius = 5.4f, BottomRadius = 5.4f, Height = 0.05f, RadialSegments = 28 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.3f, 0.72f, 0.82f, 0.9f), EmissionEnabled = true, Emission = new Color("2FA7C4"), EmissionEnergyMultiplier = 0.7f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, Metallic = 0.3f,
            },
        });
        // The glitter that shows between the branches from the trail
        level.AddChild(new MeshInstance3D
        {
            Position = Middle + Vector3.Up * 3.4f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new SphereMesh { Radius = 6.5f, Height = 7f },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(0.35f, 1.1f, 1.25f, 0.2f), DisableFog = true,
                DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha, DistanceFadeMinDistance = 12, DistanceFadeMaxDistance = 26,
            },
        });
        // An islet in the middle, its shores gentle enough to walk up
        var shore = new Vector3[32];
        for (int i = 0; i < 16; i++) (shore[i], shore[i + 16]) = (Way(i * 22.5f) * 3.1f, Way(i * 22.5f) * 1.6f + Vector3.Up * 0.5f);
        Blocks.Solid(level, "SpringIslet", Middle, new ConvexPolygonShape3D { Points = shore });
        Organic.Add(level, Organic.Shell(0.52f, y => y > 0.5f ? 0 : 3.1f - 3f * y, 0.1f, 4f), Organic.Paint("5E9040", "6BA84C"), Middle);
        level.AddChild(new OmniLight3D { Position = Middle + Vector3.Up * 3f, LightColor = new Color("9FF0FF"), LightEnergy = 11f, OmniRange = 22f });
        level.AddChild(new OmniLight3D { Position = At(158, Radius + 6.5f, 6f), LightColor = new Color("E4F2D8"), LightEnergy = 8f, OmniRange = 20f });

        // Two rocks to fly out again by, for whoever came over the top alone
        var rock = Organic.Rock();
        foreach (var (name, a, away, tall) in new[] { ("SpringRockLow", 62f, 7.9f, 3.2f), ("SpringRockHigh", 88f, 9.1f, 5.5f) })
        {
            Blocks.Solid(level, name, At(a, away, tall / 2 - 0.5f), new CylinderShape3D { Radius = 1.4f, Height = tall + 1 });
            Organic.Add(level, Organic.Shell(tall + 0.5f, y => y > tall + 0.45f ? 0 : 1.45f + 0.7f * Mathf.Exp(-y), 0.12f, a), rock, At(a, away, -0.5f));
        }

        var random = new RandomNumberGenerator { Seed = 29 };
        foreach (var (a, away, size) in new[] { (20f, 8.6f, 5.6f), (300f, 8.8f, 6.4f), (250f, 9f, 4.8f) }) // their crowns show over the ring
        {
            kit.Place(level, "dead_tree", At(a, away), a, size);
            Blocks.Solid(level, $"SpringTree{a:0}", At(a, away, 2), new CylinderShape3D { Radius = 0.09f * size, Height = 5 });
        }
        for (int i = 0; i < 46; i++)
        {
            float a = i * 137.5f % 360, away = random.RandfRange(5.9f, 10.4f);
            if (away < 9.5f && a is > 140 and < 225) continue; // the way in
            var (model, size) = (i % 6) switch { 0 => ("flower", 4.5f), 1 => ("moss", 2.6f), 2 => ("rock", 0.8f), 3 => ("flower", 2.6f), _ => ("grass_tuft", 1.5f) };
            kit.Place(level, model, At(a, away), i, size * random.RandfRange(0.8f, 1.2f));
        }
        foreach (var (name, a) in new[] { ("FrogSpringA", 285f), ("FrogSpringB", 20f) })
            level.AddChild(new AnimalMount { Name = name, Saddled = false, Position = At(a, 4.3f), Rotation = Facing(a + 180) });
    }
}
