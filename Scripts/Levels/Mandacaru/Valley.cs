using Godot;
using CoopWalk.Levels.Art;
using System.Linq;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The first stretch, a tutorial in disguise. Things worth poking at teach each fairy her trick
/// before the canyon asks for all of them together:
/// - a chest on a rock pillar: Ipe grows a seed into a lift, and someone else rides it up;
/// - a pond with frogs; the saddled one sleeps in a hollow log until Irupe's light wakes it;
/// - a gourd over the trail: the frog's tongue tips it onto whoever stands below;
/// - stones lying about, for Jaru;
/// - the canyon: a broken bridge hangs down the far wall, out of flying reach. The tongue hauls it
///   up, but it falls back unless Jaru puts a stone on its loose end.
/// </summary>
public static class Valley
{
    public static readonly Vector2 Pillar = new(-10.6f, -50f);
    private static readonly Vector2 Hollow = Terrain.Pond + new Vector2(6.5f, -1.5f);
    private static readonly Vector2 GourdAt = new(Terrain.PathX(-66f), -66f);
    // Higher than any jump or flight. Not than every throw: from the overlook slope beside it (up to 5 m
    // higher), or with Jaru in the air, a full throw can land Sumare on top
    private const float PillarHeight = 15f;

    /// <summary>Whether the dressing must leave a spot free for these pieces.</summary>
    public static bool Occupies(float x, float z)
    {
        var at = new Vector2(x, z);
        return at.DistanceTo(Pillar) < 8 || at.DistanceTo(Terrain.Pond) < 11 || at.DistanceTo(Hollow) < 5 ||
               at.DistanceTo(GourdAt + new Vector2(-5, 0)) < 3;
    }

    public static void Build(Node level, ForestKit kit)
    {
        BuildChest(level, kit);
        BuildPond(level, kit);
        BuildGourd(level);
        BuildBridge(level);

        // Stones for Jaru: one by the pond to play with, one near the canyon
        Stone(level, "StonePond", Terrain.Pond + new Vector2(-6, -8));
        Stone(level, "StoneBridge", new Vector2(Terrain.PathX(-93) - 5, -93));
    }

    private static void BuildChest(Node level, ForestKit kit)
    {
        var foot = Terrain.On(Pillar.X, Pillar.Y);
        float top = foot.Y + PillarHeight;
        var rock = Props.Rough(new Color("5C5258"), 0.3f);
        Box(level, "Pillar", new Vector3(Pillar.X, (top + foot.Y - 2) / 2, Pillar.Y), new Vector3(4.5f, top - foot.Y + 2, 4.5f), rock);
        // A lip on the seed's side, so stepping off the risen pad onto the pillar has no gap
        Box(level, "PillarLip", new Vector3(Pillar.X - 2.35f, top - 0.15f, Pillar.Y), new Vector3(0.2f, 0.3f, 2.5f), rock);
        level.AddChild(new TreasureChest { Name = "Chest", Position = new Vector3(Pillar.X, top, Pillar.Y), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) });

        // Ipe's seed at the foot, on the trail side: its pad rises level with the top
        var seed = Terrain.On(Pillar.X - 3.3f, Pillar.Y);
        level.AddChild(new GrowPlant { Name = "ChestSeed", Position = seed, MaxHeight = top - seed.Y - 0.1f });
    }

    private static void BuildPond(Node level, ForestKit kit)
    {
        var center = Terrain.On(Terrain.Pond.X, Terrain.Pond.Y);
        level.AddChild(new MeshInstance3D
        {
            Name = "PondWater",
            Position = center + Vector3.Up * 0.42f,
            Mesh = new CylinderMesh { TopRadius = 6.2f, BottomRadius = 6.2f, Height = 0.05f, RadialSegments = 24 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.28f, 0.4f, 0.46f, 0.9f),
                EmissionEnabled = true,
                Emission = new Color("1E3440"),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.05f,
                Metallic = 0.3f,
            },
        });
        var random = new RandomNumberGenerator { Seed = 5 };
        for (int i = 0; i < 14; i++)
        {
            float angle = i * Mathf.Tau / 14 + random.RandfRange(-0.15f, 0.15f);
            var at = Terrain.Pond + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * random.RandfRange(6.8f, 8f);
            kit.Place(level, i % 3 == 0 ? "blade_clump" : "rock", Terrain.On(at.X, at.Y), angle, random.RandfRange(0.8f, 1.6f));
        }

        // The wild frogs, for show
        foreach (var (name, angle) in new[] { ("FrogA", 2.6f), ("FrogB", 3.6f), ("FrogC", 4.4f) })
        {
            var at = Terrain.Pond + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 6.4f;
            level.AddChild(new AnimalMount { Name = name, Saddled = false, Position = Terrain.On(at.X, at.Y), Rotation = new Vector3(0, -angle + Mathf.Pi / 2, 0) });
        }

        // The saddled frog, asleep in a dark hollow log
        var log = Terrain.On(Hollow.X, Hollow.Y);
        var bark = Props.Rough(new Color("2A2020"), 0.4f);
        Box(level, "HollowRoof", log + new Vector3(0, 2.3f, 0), new Vector3(3.6f, 0.6f, 4.5f), bark);
        Box(level, "HollowWallN", log + new Vector3(0, 1f, -2), new Vector3(3.6f, 2.2f, 0.5f), bark);
        Box(level, "HollowWallS", log + new Vector3(0, 1f, 2), new Vector3(3.6f, 2.2f, 0.5f), bark);
        Box(level, "HollowBack", log + new Vector3(1.6f, 1f, 0), new Vector3(0.5f, 2.2f, 4f), bark);
        kit.Place(level, "moss", log + new Vector3(0, 2.6f, 0), 0.4f, 3.5f);
        level.AddChild(new AnimalMount { Name = "SleepyFrog", Asleep = true, Position = log + new Vector3(0.4f, 0, 0), Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
    }

    /// <summary>A crooked dead branch over the trail with the gourd hanging from its tip.</summary>
    private static void BuildGourd(Node level)
    {
        var bark = Props.Rough(new Color("1C1516"), 0.4f);
        var post = Terrain.On(GourdAt.X - 5, GourdAt.Y);
        Box(level, "GourdPost", post + new Vector3(0, 4.5f, 0), new Vector3(0.9f, 9f, 0.9f), bark);
        var tip = new Vector3(GourdAt.X, post.Y + 8.4f, GourdAt.Y);
        level.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(5.6f, 0.5f, 0.5f) },
            MaterialOverride = bark,
            Position = (post + Vector3.Up * 8.7f + tip) / 2,
            Rotation = new Vector3(0, 0, -0.06f),
        });
        level.AddChild(new Gourd { Name = "Gourd", Position = tip, CordLength = 3.5f, Rotation = new Vector3(0, Mathf.Pi, 0) });
    }

    private static void BuildBridge(Node level)
    {
        var near = Terrain.OnPath(Terrain.CanyonSouth + 2f);
        near.Y = 0;
        var hinge = Terrain.OnPath(Terrain.CanyonNorth - 1.5f);
        hinge.Y = Terrain.FarShelf;
        var flat = new Vector3(near.X - hinge.X, 0, near.Z - hinge.Z);
        var bridge = new SwingBridge
        {
            Name = "Bridge",
            Position = hinge,
            Basis = Basis.LookingAt(-flat.Normalized(), Vector3.Up),
            Length = hinge.DistanceTo(near) + 1f,
            RestPitchDegrees = Mathf.RadToDeg(Mathf.Atan2(hinge.Y - near.Y, flat.Length())),
        };
        level.AddChild(bridge);

        // The snapped ropes on the near edge: a clue that a bridge belongs here
        var wood = Props.Rough(new Color("5B4433"), 0.5f);
        var side = flat.Normalized().Cross(Vector3.Up);
        foreach (float s in new[] { -1f, 1f })
        {
            var at = near + side * s * 2.7f + flat.Normalized() * 1.5f;
            level.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.4f, Height = 4f, RadialSegments = 7 },
                MaterialOverride = wood,
                Position = at + Vector3.Up * 1.5f,
            });
            level.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.1f, 1.6f, 0.1f) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("8C7A5C") },
                Position = at + Vector3.Up * 2.5f - flat.Normalized() * 0.5f,
                Rotation = new Vector3(0.5f, 0, 0.3f * s),
            });
        }
    }

    private static void Stone(Node level, string name, Vector2 at) =>
        level.AddChild(new HeavyObject { Name = name, DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = Terrain.On(at.X, at.Y) + Vector3.Up * 1f });

    private static void Box(Node level, string name, Vector3 at, Vector3 size, Material material)
    {
        var body = new StaticBody3D { Name = name, Position = at, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        // The visual sits next to the body, not in it: the navigation bake reads the collision only
        level.AddChild(new MeshInstance3D { Name = name + "Mesh", Position = at, Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        level.AddChild(body);
    }
}
