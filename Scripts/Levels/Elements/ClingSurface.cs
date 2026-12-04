using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A marked wall the Heavy fairy's spines can cling to. A solid, static block; origin at the
/// bottom center. The pale spine dots are the mark players learn to look for.
/// </summary>
public partial class ClingSurface : StaticBody3D
{
    private const float DotSpacing = 0.8f;

    [Export] public Vector3 Size { get; set; } = new(4, 7, 0.5f);

    public override void _Ready()
    {
        var center = new Vector3(0, Size.Y / 2, 0);
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Size }, Position = center });
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = Size },
            MaterialOverride = Props.Rough(new Color(0.24f, 0.42f, 0.22f), 0.35f),
            Position = center,
        });

        // Pale thorns sticking out of both faces
        var dot = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.07f, Height = 0.18f, RadialSegments = 5, Rings = 0 };
        var pale = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.92f, 0.75f) };
        for (float x = -Size.X / 2 + DotSpacing / 2; x < Size.X / 2; x += DotSpacing)
            for (float y = DotSpacing / 2; y < Size.Y; y += DotSpacing)
                foreach (float side in new[] { -1f, 1f })
                    AddChild(new MeshInstance3D
                    {
                        Mesh = dot,
                        MaterialOverride = pale,
                        Position = new Vector3(x, y, side * (Size.Z / 2 + 0.07f)),
                        Rotation = new Vector3(side * Mathf.Pi / 2, 0, 0),
                    });
    }
}
