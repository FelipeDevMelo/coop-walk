using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// An animal the Small fairy can talk to and ride, waiting at a fixed spot (only the frog so far).
/// Which mount she rides is replicated on the fairy herself, so every peer just moves the model
/// under her; once she gets off it goes back home. Origin at floor level.
/// </summary>
public partial class AnimalMount : Node3D
{
    public const string Group = "mounts";

    private Vector3 _home;
    private Label3D _tag;

    public override void _Ready()
    {
        AddToGroup(Group);
        _home = Position;

        var green = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.75f, 0.25f) };
        var dark = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.08f, 0.05f) };
        Ball(green, 0.45f, new Vector3(0, 0.3f, 0), new Vector3(1.1f, 0.65f, 1.3f));
        foreach (float side in new[] { -1f, 1f })
        {
            Ball(green, 0.14f, new Vector3(side * 0.22f, 0.62f, -0.4f), Vector3.One);
            Ball(dark, 0.07f, new Vector3(side * 0.22f, 0.66f, -0.52f), Vector3.One);
            Ball(green, 0.2f, new Vector3(side * 0.45f, 0.15f, 0.3f), new Vector3(0.8f, 0.7f, 1.6f));
        }

        _tag = WorldLabels.Tag(22);
        _tag.Position = new Vector3(0, 1.2f, 0);
        _tag.Text = "Frog";
        AddChild(_tag);
    }

    /// <summary>Called every frame on every peer with the fairy riding this animal, or null.</summary>
    public void Follow(FairyCharacter rider)
    {
        _tag.Visible = rider == null;
        if (rider != null)
        {
            GlobalPosition = rider.GlobalPosition;
            Rotation = new Vector3(0, rider.Rotation.Y, 0);
        }
        else Position = _home;
    }

    private void Ball(Material material, float radius, Vector3 at, Vector3 scale) => AddChild(new MeshInstance3D
    {
        Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 10, Rings = 5 },
        MaterialOverride = material,
        Position = at,
        Scale = scale,
    });
}
