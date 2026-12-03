using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A marked spot on a wall where Swift grows a branch platform of fixed shape. The branch lasts only
/// while she holds her magic on it. The golden flower is the mark (unlike Heavy's spiny walls).
/// Origin on the wall surface; the branch grows toward local +Z. The host replicates the extension.
/// </summary>
public partial class GrowBranch : Node3D
{
    private const float GrowPerSecond = 2.5f;
    private const float SolidAt = 0.6f;

    [Export] public Vector3 Size { get; set; } = new(2f, 0.3f, 2f);

    private float _extension;
    private CollisionShape3D _shape;
    private MeshInstance3D _wood;

    [Export]
    public float Extension
    {
        get => _extension;
        set
        {
            _extension = Mathf.Clamp(value, 0f, 1f);
            Apply();
        }
    }

    public bool Solid => _extension >= SolidAt;

    public override void _Ready()
    {
        var gold = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.82f, 0.1f),
            EmissionEnabled = true,
            Emission = new Color(0.8f, 0.6f, 0f),
        };
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.35f, Height = 0.08f, RadialSegments = 5 },
            MaterialOverride = gold,
            Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
        });

        var body = new AnimatableBody3D { SyncToPhysics = false };
        AddChild(body);
        _shape = new CollisionShape3D { Shape = new BoxShape3D { Size = Size }, Position = new Vector3(0, 0, Size.Z / 2), Disabled = true };
        body.AddChild(_shape);
        _wood = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = Size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.32f, 0.18f) },
        };
        AddChild(_wood);
        Apply();
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Extension"));
    }

    /// <summary>Whether Swift's aim point is on the mark or on the grown branch.</summary>
    public bool IsAimedAt(Vector3 point)
    {
        var local = (IsInsideTree() ? GlobalTransform : Transform).AffineInverse() * point;
        var nearest = new Vector3(0, 0, Mathf.Clamp(local.Z, 0, Size.Z * _extension));
        return local.DistanceTo(nearest) < 1.3f;
    }

    /// <summary>Host only.</summary>
    public void Step(bool held, float dt) =>
        Extension = Mathf.MoveToward(_extension, held ? 1f : 0f, GrowPerSecond * dt);

    private void Apply()
    {
        if (_wood == null) return;
        _wood.Visible = _extension > 0.01f;
        _wood.Scale = new Vector3(1, 1, Mathf.Max(_extension, 0.01f));
        _wood.Position = new Vector3(0, 0, Size.Z * _extension / 2);
        _shape.SetDeferred(CollisionShape3D.PropertyName.Disabled, !Solid);
    }
}
