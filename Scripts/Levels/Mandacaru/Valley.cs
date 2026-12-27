using Godot;
using CoopWalk.Levels.Art;
using System.Linq;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The first stretch, a tutorial in disguise. Things worth poking at teach each fairy her trick
/// before the canyon asks for all of them together:
/// - a chest on a rock pillar: Ipe grows a seed into a lift, and someone else rides it up;
/// - a pond with frogs; the saddled one sleeps in a hollow log until Irupe's light wakes it;
/// - a gourd over the trail: the frog's tongue pulls it, or Jaru's stone hits it, and it breaks on whoever stands below;
/// - stones lying about, for Jaru;
/// - the canyon: a broken bridge hangs down the far wall, out of flying reach. The tongue hauls it
///   up, but it falls back unless Jaru puts a stone on its loose end.
/// </summary>
public static class Valley
{
    public static readonly Vector2 Pillar = new(-20f, -80f);
    private static readonly Vector2 Hollow = Terrain.Pond + new Vector2(6.5f, -1.5f);
    private static readonly Vector2 GourdAt = new(Terrain.PathX(-66f), -66f);
    // Out of reach of every jump and flight, also from the overlook slope and the canyon's far side: Ipe
    // glides some 45 m from up there, so the pillar stands well between them. "--pillar-test" guards it
    private const float PillarHeight = 17f;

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
        var rock = Organic.Rock();
        Blocks.Solid(level, "Pillar", new Vector3(Pillar.X, (top + foot.Y - 2) / 2, Pillar.Y), new Vector3(4.5f, top - foot.Y + 2, 4.5f));
        // The look: a weathered column of rock, wider at the foot
        Organic.Add(level, Organic.Shell(PillarHeight + 1.95f, y => (2.55f + 0.9f * Mathf.Exp(-y * 0.5f)) * (y > PillarHeight + 1.85f ? 0 : 1), 0.16f, 6f), rock, foot + Vector3.Down * 2);
        // A lip on the seed's side, so stepping off the risen pad onto the pillar has no gap
        Blocks.Box(level, "PillarLip", new Vector3(Pillar.X + 2.35f, top - 0.15f, Pillar.Y), new Vector3(0.2f, 0.3f, 2.5f), rock);
        level.AddChild(new TreasureChest { Name = "Chest", Position = new Vector3(Pillar.X, top, Pillar.Y), Rotation = new Vector3(0, Mathf.Pi / 2, 0) });

        // Ipe's seed at the foot, on the trail side: its pad rises level with the top
        var seed = Terrain.On(Pillar.X + 3.3f, Pillar.Y);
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
        var bark = Organic.Bark();
        Blocks.Solid(level, "HollowRoof", log + new Vector3(0, 2.3f, 0), new Vector3(3.6f, 0.6f, 4.5f));
        Blocks.Solid(level, "HollowWallN", log + new Vector3(0, 1f, -2), new Vector3(3.6f, 2.2f, 0.5f));
        Blocks.Solid(level, "HollowWallS", log + new Vector3(0, 1f, 2), new Vector3(3.6f, 2.2f, 0.5f));
        Blocks.Solid(level, "HollowBack", log + new Vector3(1.6f, 1f, 0), new Vector3(0.5f, 2.2f, 4f));
        // A fallen trunk lying on its side: a shell turned over, open at the end the frog looks out of
        var trunk = Organic.Add(level, Organic.Shell(4.6f, y => 2.05f + 0.12f * Mathf.Sin(y * 2) - 2.05f * Mathf.SmoothStep(4.3f, 4.6f, y), 0.16f, 8f, (y, a) => y < 0.12f), bark, log + new Vector3(-2.1f, 0.75f, 0));
        trunk.Rotation = new Vector3(0, 0, -Mathf.Pi / 2);
        kit.Place(level, "moss", log + new Vector3(0, 2.6f, 0), 0.4f, 3.5f);
        level.AddChild(new AnimalMount { Name = "SleepyFrog", Asleep = true, Position = log + new Vector3(0.4f, 0, 0), Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
    }

    /// <summary>A crooked dead branch over the trail with the gourd hanging from its tip.</summary>
    private static void BuildGourd(Node level)
    {
        var bark = Organic.Bark();
        var post = Terrain.On(GourdAt.X - 5, GourdAt.Y);
        Blocks.Solid(level, "GourdPost", post + new Vector3(0, 4.5f, 0), new Vector3(0.9f, 9f, 0.9f));
        var tip = new Vector3(GourdAt.X, post.Y + 8.4f, GourdAt.Y);
        // One crooked dead tree: up, over the trail and down to the tip
        var reach = tip - post;
        Organic.Add(level, Organic.Limb(new Vector3[]
        {
            new(0.1f, -0.8f, 0), new(-0.3f, 3f, 0.15f), new(0.25f, 6.4f, -0.1f), new(1.6f, 8.7f, 0), new(3.4f, 8.5f, 0.15f), reach, reach + new Vector3(0.9f, 0.5f, 0.2f),
        }, 0.6f, 0.08f, 2), bark, post);
        Organic.Add(level, Organic.Limb(new Vector3[] { new(0.3f, 6.6f, 0), new(-0.8f, 8.2f, 0.4f), new(-0.7f, 9.8f, 0.2f), new(-1.7f, 11f, 0.6f) }, 0.32f, 0.03f, 4), bark, post);
        level.AddChild(new Gourd { Name = "Gourd", Position = tip, CordLength = 3.5f, Rotation = new Vector3(0, Mathf.Pi, 0) });
    }

    // Low enough for the smallest fairy to step on without a jump
    private const float DeckLift = 0.05f, LandingReach = 1.45f;

    private static void BuildBridge(Node level)
    {
        // The ground is made of 2 m squares, so its edges are at -100 and -118
        var near = Terrain.OnPath(Terrain.CanyonSouth + 2.4f);
        near.Y = DeckLift;
        var lip = Terrain.OnPath(Terrain.CanyonNorth - 1f);
        lip.Y = Terrain.FarShelf + DeckLift;
        var flat = new Vector3(near.X - lip.X, 0, near.Z - lip.Z);
        var facing = Basis.LookingAt(-flat.Normalized(), Vector3.Up);
        // The trail meets the edge at an angle: a landing of planks reaches past it on both sides, and the ropes start there
        var hinge = lip + flat.Normalized() * LandingReach;
        BuildLanding(level, lip, facing);
        flat = new Vector3(near.X - hinge.X, 0, near.Z - hinge.Z);
        var bridge = new SwingBridge
        {
            Name = "Bridge",
            Position = hinge,
            Basis = facing,
            Across = new Vector3(0, near.Y - hinge.Y, flat.Length()),
            OnShore = 1.4f * flat.Length() / Mathf.Abs(flat.Z),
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

    /// <summary>Planks on two beams, level with the shelf, from firm ground to where the bridge hangs.</summary>
    private static void BuildLanding(Node level, Vector3 lip, Basis facing)
    {
        const float back = 2.4f, width = 6.4f;
        var wood = Props.Rough(new Color("5B4433"), 0.5f);
        var size = new Vector3(width, 0.3f, back + LandingReach);
        var body = new StaticBody3D { Name = "BridgeLanding", Basis = facing, Position = lip, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        var middle = new Vector3(0, -size.Y / 2, (LandingReach - back) / 2);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = middle });
        const int planks = 6;
        for (int i = 0; i < planks; i++)
            body.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(width - 0.25f * (i * 2 % 3), size.Y, size.Z / planks * 0.9f) },
                MaterialOverride = wood,
                Position = middle + new Vector3(0.1f * (i % 3 - 1), 0, size.Z * ((i + 0.5f) / planks - 0.5f)),
                Rotation = new Vector3(0, (i % 3 - 1) * 0.02f, 0),
            });
        foreach (float side in new[] { -2.2f, 2.2f })
            body.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.24f, Height = 5.5f, RadialSegments = 7 },
                MaterialOverride = wood,
                Position = new Vector3(side, -0.5f, LandingReach - 2.9f),
                Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
            });
        level.AddChild(body);
    }

    private static void Stone(Node level, string name, Vector2 at) =>
        level.AddChild(new HeavyObject { Name = name, DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = Terrain.On(at.X, at.Y) + Vector3.Up * 1f });
}
