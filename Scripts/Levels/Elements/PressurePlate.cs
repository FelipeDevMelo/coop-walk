using Godot;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A plate on the ground. Active while a fairy or a heavy object stands on it
/// (or only an object, when <see cref="RequiresObject"/> is set). Place it at floor level.
/// Every peer computes the state from replicated positions.
/// </summary>
public partial class PressurePlate : Area3D, ITrigger
{
    [Export] public Vector3 Size { get; set; } = new(2.5f, 0.2f, 2.5f);

    /// <summary>Only stones and boulders press it (fairies are too light).</summary>
    [Export] public bool RequiresObject { get; set; }

    public bool IsActive => GetOverlappingBodies().Any(b => b is HeavyObject || (!RequiresObject && b is FairyCharacter));

    private StandardMaterial3D _mat;

    public override void _Ready()
    {
        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(Size.X, 0.5f, Size.Z) },
            Position = new Vector3(0, 0.25f, 0),
        });
        _mat = new StandardMaterial3D();
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = Size },
            MaterialOverride = _mat,
            Position = new Vector3(0, Size.Y / 2, 0),
        });
        if (RequiresObject)
        {
            var sign = WorldLabels.Sign("stone only", 32);
            sign.Position = new Vector3(0, 0.8f, 0);
            AddChild(sign);
        }
    }

    public override void _Process(double delta)
    {
        _mat.AlbedoColor = IsActive ? Colors.LimeGreen : (RequiresObject ? new Color(0.85f, 0.45f, 0.1f) : Colors.OrangeRed);
    }
}
