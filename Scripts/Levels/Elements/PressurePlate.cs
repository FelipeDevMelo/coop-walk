using Godot;
using CoopWalk.Levels.Art;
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

    /// <summary>Only a fairy bigger than Small presses it, standing on it: throwing her or a stone up there is no way round the climb.</summary>
    [Export] public bool Stiff { get; set; }

    public bool IsActive => GetOverlappingBodies().Any(b => b is HeavyObject && !Stiff || b is FairyCharacter f && Presses(f.Fairy));

    private bool Presses(FairyType type) => !RequiresObject && !(Stiff && type == FairyType.Small);

    private StandardMaterial3D _mat;

    public override void _Ready()
    {
        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(Size.X, 0.5f, Size.Z) },
            Position = new Vector3(0, 0.25f, 0),
        });
        Props.Place(this, "slab", Vector3.Zero, new Vector3(Size.X, Size.Y, Size.Z));
        // A glowing ring on the slab shows its state
        _mat = new StandardMaterial3D { EmissionEnabled = true };
        AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.24f, OuterRadius = 0.3f },
            MaterialOverride = _mat,
            Position = new Vector3(0, Size.Y, 0),
            Scale = new Vector3(Size.X, 0.3f, Size.Z),
        });
        if (RequiresObject)
            // Standing stones around it: only a stone satisfies it
            for (int i = 0; i < 4; i++)
            {
                float angle = Mathf.Pi / 4 + Mathf.Pi / 2 * i;
                var at = new Vector3(Mathf.Cos(angle) * Size.X * 0.55f, 0.2f, Mathf.Sin(angle) * Size.Z * 0.55f);
                Props.Place(this, "stone", at, new Vector3(0.25f, 0.55f, 0.25f), angle);
            }
    }

    public override void _Process(double delta)
    {
        var color = IsActive ? new Color(0.45f, 1f, 0.5f) : new Color(1f, 0.7f, 0.25f);
        _mat.AlbedoColor = _mat.Emission = color;
        _mat.EmissionEnergyMultiplier = IsActive ? 2f : 0.5f;
    }
}
