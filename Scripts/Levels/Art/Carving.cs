using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// A picture cut into stone or bark, in the title screen's woodcut style: it tells without words what can be
/// done here. Projected on the surface, so it follows the bumps of a rock face or a trunk, and only on what
/// was marked as its surface: a fairy who walks over it is not painted.
/// </summary>
public static class Carving
{
    private const uint SurfaceLayer = 1 << 9; // render layer only carved surfaces are on (besides their own)
    private const float FloorTop = 0.1f; // just over the uneven lawn; feet hardly sink in, so it needs no collision

    private static readonly StandardMaterial3D Stone = Props.Rough(new Color("9A9080"), 0.35f);

    /// <summary>A flat stone let into the ground, read by whoever walks north (or as turned by yaw).</summary>
    public static void OnFloor(Node level, string picture, Vector3 at, float size, float yaw = 0)
    {
        var slab = new MeshInstance3D
        {
            Name = $"Carving_{picture}",
            Mesh = new CylinderMesh
            {
                TopRadius = size * 0.55f, BottomRadius = size * 0.6f, Height = 0.4f, RadialSegments = 13, Rings = 1,
            },
            MaterialOverride = Stone,
            Position = at + Vector3.Up * (FloorTop - 0.2f),
            Rotation = new Vector3(0, yaw, 0),
        };
        slab.Layers |= SurfaceLayer;
        level.AddChild(slab);
        slab.AddChild(Picture(picture, new Vector3(size, 0.6f, size)));
    }

    /// <summary>On an upright surface that faces south (+Z), where players come from.</summary>
    public static void OnWall(Node level, Node surface, string picture, Vector3 at, float size, float depth)
    {
        Mark(surface);
        var decal = Picture(picture, new Vector3(size, depth, size));
        decal.Position = at;
        decal.RotationDegrees = new Vector3(90, 0, 0);
        level.AddChild(decal);
    }

    private static Decal Picture(string picture, Vector3 size) => new()
    {
        TextureAlbedo = GD.Load<Texture2D>($"res://Assets/Carvings/{picture}.svg"),
        Size = size,
        CullMask = SurfaceLayer,
        AlbedoMix = 0.9f,
        UpperFade = 0.01f,
        LowerFade = 0.01f,
        NormalFade = 0.2f,
    };

    private static void Mark(Node node)
    {
        if (node is VisualInstance3D visual) visual.Layers |= SurfaceLayer;
        foreach (var child in node.GetChildren()) Mark(child);
    }
}
