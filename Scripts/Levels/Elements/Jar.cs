using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A clay jar that breaks only when something thrown hits it (an object, or the Small fairy).
/// Once broken it stays broken and counts as an active trigger. Origin at floor level.
/// The host breaks it and replicates <see cref="Broken"/>. It can carry a painted <see cref="Mark"/>.
/// </summary>
public partial class Jar : StaticBody3D, ITrigger, IKept, IBreakable
{
    /// <summary>Times the normal jar, 0.8 m wide and 1 m tall.</summary>
    [Export] public float Size { get; set; } = 1f;
    /// <summary>A sign painted on it (a <see cref="RockArt"/> name), or none.</summary>
    [Export] public string Mark { get; set; } = "";

    /// <summary>The stone that breaks it goes back to its place: up on a rock it would be lost, and in the way.</summary>
    [Export] public bool ReturnsStone { get; set; }

    private float Radius => 0.4f * Size;
    private float Height => Size;
    private const float HitMargin = 0.35f; // covers the distance a projectile travels between checks

    private bool _broken;
    private CollisionShape3D _shape;
    private Node3D _mesh;

    [Export]
    public bool Broken
    {
        get => _broken;
        set
        {
            if (_broken == value) return;
            _broken = value;
            Apply();
            if (!value) return;
            GD.Print($"{Name} breaks");
            OnBroken();
        }
    }

    public bool IsActive => _broken;

    public int Kept { get => Broken ? 1 : 0; set => Broken = value != 0; }

    public override void _Ready()
    {
        var center = new Vector3(0, Height / 2, 0);
        _shape = new CollisionShape3D { Shape = new CylinderShape3D { Radius = Radius, Height = Height }, Position = center };
        AddChild(_shape);
        _mesh = BuildLook();
        for (int i = 0; Mark != "" && i < 4; i++)
        {
            float yaw = Mathf.Pi / 2 * i;
            // A child of the shown model, so it goes away with it; undo the model's scale
            var way = Vector3.Back.Rotated(Vector3.Up, yaw);
            RockArt.Paint(_mesh, Mark, way * 0.53f + Vector3.Up * 0.5f, yaw, 0.62f, RockArt.Chalk);
        }
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Broken"));
        Apply();
    }

    /// <summary>What is seen while it is whole.</summary>
    protected virtual Node3D BuildLook() => Props.Place(this, "jar", Vector3.Zero, Vector3.One * Size);

    /// <summary>On every peer, when it breaks.</summary>
    protected virtual void OnBroken() { }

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
