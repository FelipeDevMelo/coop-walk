using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>Solid pieces the static builders of this level share, known to the bot map.</summary>
public static class Blocks
{
    public static void Box(Node level, string name, Vector3 at, Vector3 size, Material material)
    {
        // The visual sits next to the body, not in it: the navigation bake reads the collision only
        level.AddChild(new MeshInstance3D { Name = name + "Mesh", Position = at, Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        Solid(level, name, at, size);
    }

    /// <summary>Collision without a visual.</summary>
    public static void Solid(Node level, string name, Vector3 at, Vector3 size) => Solid(level, name, at, new BoxShape3D { Size = size });

    public static void Solid(Node level, string name, Vector3 at, Shape3D shape)
    {
        var body = new StaticBody3D { Name = name, Position = at, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = shape });
        level.AddChild(body);
    }

    /// <summary>The height of a den's mouth: only Sumare fits.</summary>
    public const float DenGap = 1.25f;

    /// <summary>The walls and roof of a den 2.8 m wide inside, its low mouth toward +X. Collision only.</summary>
    public static void Den(Node level, string name, Vector3 at)
    {
        const float half = 1.4f, tall = 2f, wall = 0.3f;
        Solid(level, name + "West", at + new Vector3(-half, tall / 2, 0), new Vector3(wall, tall, half * 2 + wall));
        Solid(level, name + "North", at + new Vector3(0, tall / 2, -half), new Vector3(half * 2, tall, wall));
        Solid(level, name + "South", at + new Vector3(0, tall / 2, half), new Vector3(half * 2, tall, wall));
        Solid(level, name + "Front", at + new Vector3(half, (tall + DenGap) / 2, 0), new Vector3(wall, tall - DenGap, half * 2 + wall));
        Solid(level, name + "Roof", at + new Vector3(0, tall + 0.2f, 0), new Vector3(half * 2 + 0.3f, 0.4f, half * 2 + 0.3f));
    }

    /// <summary>A crooked dry stem drooping under a glowing seed pod: it says from afar that something is there.</summary>
    public static void Beacon(Node level, Vector3 at, float height)
    {
        float lean = Mathf.PosMod(at.X * 1.7f, 1f) < 0.5f ? 1 : -1;
        var tip = new Vector3(lean * 0.95f, height * 0.88f, 0.1f);
        var stem = new[] { new Vector3(0, -0.3f, 0), new Vector3(-0.25f * lean, height * 0.4f, 0.12f), new Vector3(0.1f * lean, height * 0.85f, 0), new Vector3(0.55f * lean, height, 0), tip };
        Organic.Add(level, Organic.Limb(stem, 0.17f, 0.05f, at.X), Organic.Bark(), at);
        level.AddChild(new MeshInstance3D
        {
            Position = at + tip + Vector3.Down * 0.3f,
            Mesh = new SphereMesh { Radius = 0.24f, Height = 0.72f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(2.2f, 1.7f, 0.7f), DisableFog = true,
            },
        });
        level.AddChild(new OmniLight3D { Position = at + tip + Vector3.Down * 0.4f, LightColor = new Color("FFD36B"), LightEnergy = 2.5f, OmniRange = 9f });
    }
}
