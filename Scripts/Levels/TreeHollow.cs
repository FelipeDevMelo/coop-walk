using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels;

/// <summary>
/// A hollow high in the Mother Tree's trunk, on a shelf of wood-ear fungus, in sight of where everyone starts
/// and out of reach: the way up is a flyer resting on Jaru's head while she clings to the spiny vine beside
/// it, and at first her spines are too short for that. A place to come back to.
/// </summary>
public static class TreeHollow
{
    // One flight (4.2 m) from the ground to her head, one more to the shelf
    private const float ShelfTop = 7.6f, ShelfRadius = 1.9f, Trunk = 4.2f;
    private const float VineAt = 150, ShelfAt = 117; // degrees around the trunk, 180 facing the spawn

    public static void Build(Node level, Vector3 tree)
    {
        var (vine, vineYaw) = Around(VineAt);
        level.AddChild(new ClingSurface
        {
            Name = "TreeSpines", Position = tree + vine * 4.65f, Rotation = new Vector3(0, vineYaw, 0), Size = new Vector3(3, 4.6f, 0.9f),
        });

        var (way, yaw) = Around(ShelfAt);
        var at = tree + way * (Trunk + 1.3f) + Vector3.Up * ShelfTop;
        var fungus = Organic.Clay();
        var body = new StaticBody3D { Name = "HollowShelf", Position = at + Vector3.Down * 0.3f };
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = ShelfRadius, Height = 0.6f } });
        level.AddChild(body);
        for (int i = 0; i < 4; i++)
        {
            // The shelf, and smaller ears under it that nobody can stand on
            float radius = i == 0 ? ShelfRadius : 1.25f - 0.22f * i, tall = i == 0 ? 0.62f : 0.35f;
            var foot = at + Vector3.Down * (i == 0 ? tall : 0.9f + 0.75f * i) - way * (i == 0 ? 0 : 0.7f) + way.Cross(Vector3.Up) * (0.5f * Mathf.Sin(i * 2.3f));
            Organic.Add(level, Organic.Shell(tall, y => y > tall - 0.02f ? 0 : radius * Mathf.Lerp(0.55f, 1.03f, Mathf.Sqrt(y / tall)), 0.08f, i + 2f), fungus, foot);
        }

        // The hollow behind it: a dark mouth with a swollen rim of bark
        var mouth = new Node3D { Position = tree + way * (Trunk + 0.12f) + Vector3.Up * (ShelfTop + 1.15f), Rotation = new Vector3(0, yaw, 0) };
        level.AddChild(mouth);
        mouth.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1, Height = 2 }, Scale = new Vector3(1.05f, 1.35f, 0.22f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("120B10"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        });
        var rim = new Vector3[17];
        for (int i = 0; i < rim.Length; i++)
        {
            float a = i * Mathf.Tau / (rim.Length - 1);
            rim[i] = new Vector3(Mathf.Cos(a) * 1.15f, Mathf.Sin(a) * 1.45f, 0.08f);
        }
        Organic.Add(mouth, Organic.Limb(rim, 0.26f, 0.26f, 4), Organic.Bark());
        level.AddChild(new TreasureChest { Name = "HollowChest", Position = at - way * 0.35f, Rotation = new Vector3(0, yaw, 0) });
    }

    private static (Vector3 Way, float Yaw) Around(float degrees)
    {
        var way = Vector3.Forward.Rotated(Vector3.Up, Mathf.DegToRad(degrees));
        return (way, Mathf.Atan2(way.X, way.Z));
    }
}
