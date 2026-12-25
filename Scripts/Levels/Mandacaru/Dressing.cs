using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>Trees, cacti, rocks and fireflies of the first level. The seed is fixed: every peer builds the same place.</summary>
public static class Dressing
{
    public static void Build(Node level, ForestKit kit)
    {
        var random = new RandomNumberGenerator { Seed = 41 };
        for (int i = 0; i < 230; i++)
        {
            float z = random.RandfRange(-300, -8), x = random.RandfRange(-140, 140);
            float away = Mathf.Abs(x - Terrain.PathX(z));
            if (away < 13 || InTheWay(x, z) || Cliff.Near(z)) continue;
            if (z > -88 && Mathf.Abs(x) < 75) continue; // nothing tall between the overlook and the colossus
            float scale = random.RandfRange(4f, 7.5f); // a shrub to a person, a tower to a fairy
            var tree = kit.Place(level, "dead_tree", Terrain.On(x, z), random.RandfRange(0, Mathf.Tau), scale);
            tree.RotateZ(random.RandfRange(-0.3f, 0.3f));
            if (away < 40) Trunk(level, Terrain.On(x, z), 0.42f * scale);
        }
        for (int i = 0; i < 28; i++)
        {
            float z = random.RandfRange(-290, -40);
            float x = Terrain.PathX(z) + random.RandfRange(14, 55) * (i % 2 == 0 ? 1 : -1);
            if (InTheWay(x, z) || Cliff.Near(z) || z > -95) continue;
            float scale = random.RandfRange(5f, 8.5f);
            kit.Place(level, "mandacaru", Terrain.On(x, z), random.RandfRange(0, Mathf.Tau), scale);
            Trunk(level, Terrain.On(x, z), 0.35f * scale);
        }
        for (int i = 0; i < 170; i++)
        {
            float z = random.RandfRange(-280, 20);
            float x = Terrain.PathX(z) + random.RandfRange(3.5f, 38) * (i % 2 == 0 ? 1 : -1);
            if (InTheWay(x, z)) continue;
            bool rock = i % 3 == 0;
            float yaw = random.RandfRange(0, Mathf.Tau), size = random.RandfRange(0.5f, rock ? 1.3f : 1.8f);
            if (z < 10) kit.Place(level, rock ? "rock" : "grass_tuft", Terrain.On(x, z), yaw, size); // the hub begins there, with its own
        }
        Backyard(level, kit, random);
        for (float z = -5; z > -240; z -= 16)
            if (z > Terrain.CanyonSouth || z < Terrain.CanyonNorth)
                Fireflies(level, Terrain.OnPath(z) + Vector3.Up * 2.8f);
    }

    /// <summary>
    /// What sells the insect scale, close to the trail: straw as tall as buildings, pebbles that are
    /// boulders and fallen leaves as wide as a yard.
    /// </summary>
    private static void Backyard(Node level, ForestKit kit, RandomNumberGenerator random)
    {
        for (int i = 0; i < 150; i++)
        {
            float z = random.RandfRange(-285, -6);
            float x = Terrain.PathX(z) + random.RandfRange(7, 42) * (i % 2 == 0 ? 1 : -1);
            if (InTheWay(x, z)) continue;
            kit.Place(level, "blade_clump", Terrain.On(x, z), random.RandfRange(0, Mathf.Tau), random.RandfRange(3.5f, 8f));
        }
        for (int i = 0; i < 36; i++)
        {
            float z = random.RandfRange(-280, -5);
            float x = Terrain.PathX(z) + random.RandfRange(11, 34) * (i % 2 == 0 ? 1 : -1);
            if (InTheWay(x, z) || Cliff.Near(z)) continue;
            var pebble = kit.Place(level, "rock", Terrain.On(x, z), random.RandfRange(0, Mathf.Tau), random.RandfRange(3.5f, 7f));
            ForestKit.Solidify(pebble);
        }
        for (int i = 0; i < 46; i++)
        {
            float z = random.RandfRange(-275, 8);
            float x = Terrain.PathX(z) + random.RandfRange(-16, 16);
            if (InTheWay(x, z)) continue;
            kit.Place(level, "fallen_leaf", Terrain.On(x, z) + Vector3.Up * 0.06f, random.RandfRange(0, Mathf.Tau), random.RandfRange(4f, 9f));
        }
    }

    /// <summary>What sprouts beside the trail when a stretch heals (the zone keeps it hidden until then).</summary>
    public static void Flowers(HealingZone zone, ForestKit kit, Vector2 center, float radius, ulong seed)
    {
        var random = new RandomNumberGenerator { Seed = seed };
        for (int i = 0; i < 70; i++)
        {
            float z = center.Y + random.RandfRange(-radius, radius) * 0.9f;
            float x = Terrain.PathX(z) + random.RandfRange(4.5f, 26) * (i % 2 == 0 ? 1 : -1);
            float yaw = random.RandfRange(0, Mathf.Tau), size = random.RandfRange(0.7f, 1f);
            if (InTheWay(x, z) || new Vector2(x, z).DistanceTo(center) > radius * 0.9f) continue;
            var (model, scale) = (i % 5) switch { 0 => ("flower", 7f), 1 => ("moss", 3f), _ => ("flower", 3.2f) };
            zone.Sprouts.Add(kit.Place(zone, model, Terrain.On(x, z) - zone.Position, yaw, scale * size));
        }
    }

    private static bool InTheWay(float x, float z) =>
        (z < Terrain.CanyonSouth + 5 && z > Terrain.CanyonNorth - 5) || // canyon
        Cliff.Occupies(x, z) || Palisade.Occupies(x, z) ||
        new Vector2(x, z).DistanceTo(Terrain.ColossusFoot) < 34 ||     // the colossus
        Valley.Occupies(x, z) || Detours.Occupies(x, z);

    private static void Trunk(Node level, Vector3 at, float radius)
    {
        var body = new StaticBody3D { Position = at + Vector3.Up * 4, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = radius, Height = 8 } });
        level.AddChild(body);
    }

    /// <summary>A few tiny gold lights wandering and blinking around a point of the trail.</summary>
    private static void Fireflies(Node level, Vector3 center)
    {
        var blink = new Gradient
        {
            Offsets = new[] { 0f, 0.2f, 0.45f, 0.65f, 1f },
            Colors = new[] { new Color(1, 1, 1, 0), Colors.White, new Color(1, 1, 1, 0.15f), Colors.White, new Color(1, 1, 1, 0) },
        };
        var glow = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            VertexColorUseAsAlbedo = true,
            AlbedoColor = new Color(2.4f, 1.9f, 0.8f),
            DisableFog = true,
        };
        level.AddChild(new CpuParticles3D
        {
            Position = center,
            Amount = 7,
            Lifetime = 7,
            Preprocess = 7,
            Randomness = 1,
            Mesh = new SphereMesh { Radius = 0.045f, Height = 0.09f, RadialSegments = 4, Rings = 2, Material = glow },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(6, 2, 7),
            Gravity = Vector3.Zero,
            Direction = Vector3.Up,
            Spread = 180,
            InitialVelocityMin = 0.1f,
            InitialVelocityMax = 0.45f,
            ColorRamp = blink,
        });
    }
}
