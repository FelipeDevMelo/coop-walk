using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A clay jar that breaks only when something thrown hits it (an object, or the Small fairy).
/// Once broken it stays broken and counts as an active trigger. Origin at floor level.
/// The host breaks it and replicates <see cref="Broken"/>.
/// </summary>
public partial class Jar : StaticBody3D, ITrigger
{
    private const float Radius = 0.4f;
    private const float Height = 1f;
    private const float HitMargin = 0.35f; // covers the distance a projectile travels between checks

    private bool _broken;
    private CollisionShape3D _shape;
    private MeshInstance3D _mesh;

    [Export]
    public bool Broken
    {
        get => _broken;
        set
        {
            if (_broken == value) return;
            _broken = value;
            Apply();
            if (value) GD.Print($"{Name} breaks");
        }
    }

    public bool IsActive => _broken;

    public override void _Ready()
    {
        var center = new Vector3(0, Height / 2, 0);
        _shape = new CollisionShape3D { Shape = new CylinderShape3D { Radius = Radius, Height = Height }, Position = center };
        AddChild(_shape);
        _mesh = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = Radius * 0.6f, BottomRadius = Radius, Height = Height },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.36f, 0.22f) },
            Position = center,
        };
        AddChild(_mesh);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Broken"));
        Apply();
    }

    /// <summary>Whether a projectile of the given radius centred at <paramref name="point"/> touches the jar.</summary>
    public bool IsHitBy(Vector3 point, float radius)
    {
        var d = point - GlobalPosition;
        float reach = Radius + radius + HitMargin;
        return new Vector2(d.X, d.Z).Length() < reach && d.Y > -radius && d.Y < Height + radius + HitMargin;
    }

    private void Apply()
    {
        if (_shape == null) return;
        _shape.SetDeferred(CollisionShape3D.PropertyName.Disabled, _broken);
        _mesh.Visible = !_broken;
    }
}
