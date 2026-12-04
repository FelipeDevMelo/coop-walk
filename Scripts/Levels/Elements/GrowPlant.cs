using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// Swift's magic target: a seed that grows into a tall plant while she channels her magic at it.
/// Its leaf pad works as an elevator: a fairy standing on it is lifted as it grows. It lasts only
/// while she holds the magic, then withers. The host grows it and replicates the height. Origin at floor level.
/// </summary>
public partial class GrowPlant : Node3D
{
    public const float GrowSpeed = 2f;
    private const float MinHeight = 0.15f;

    [Export] public float MaxHeight { get; set; } = 5f;

    private float _height = MinHeight;
    private BoxShape3D _stemShape;
    private CylinderMesh _stemMesh;
    private CollisionShape3D _stemShapeNode;
    private MeshInstance3D _stemMeshNode;
    private AnimatableBody3D _pad;
    private Node3D _tag;

    [Export]
    public float Height
    {
        get => _height;
        set
        {
            _height = Mathf.Clamp(value, MinHeight, MaxHeight);
            ApplyHeight();
        }
    }

    public override void _Ready()
    {
        // Stem: solid, so the plant can't be walked through
        var stem = new StaticBody3D();
        AddChild(stem);
        _stemShape = new BoxShape3D();
        _stemShapeNode = new CollisionShape3D { Shape = _stemShape };
        stem.AddChild(_stemShapeNode);
        _stemMesh = new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.35f, RadialSegments = 7 };
        _stemMeshNode = new MeshInstance3D
        {
            Mesh = _stemMesh,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.55f, 0.25f) },
        };
        AddChild(_stemMeshNode);

        // Leaf pad on top: an animatable body, so fairies standing on it ride up
        _pad = new AnimatableBody3D { SyncToPhysics = true };
        AddChild(_pad);
        _pad.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.8f, 0.2f, 1.8f) } });
        _pad.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.95f, BottomRadius = 0.85f, Height = 0.2f, RadialSegments = 8 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.38f, 0.68f, 0.3f) },
        });

        _tag = WoodSign.Mark(FairyType.Swift); // her magic makes it grow
        AddChild(_tag);
        ApplyHeight();

        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Height"));
    }

    /// <summary>Host only.</summary>
    public void Grow(float dt) => Height += GrowSpeed * dt;

    /// <summary>Host only: shrinks back when nobody holds it.</summary>
    public void Wither(float dt)
    {
        if (_height > MinHeight) Height -= GrowSpeed * dt;
    }

    private void ApplyHeight()
    {
        if (_pad == null) return;
        _stemShape.Size = new Vector3(0.6f, _height, 0.6f);
        _stemShapeNode.Position = new Vector3(0, _height / 2, 0);
        _stemMesh.Height = _height;
        _stemMeshNode.Position = new Vector3(0, _height / 2, 0);
        _pad.Position = new Vector3(0, _height + 0.1f, 0);
        _tag.Position = new Vector3(0, _height + 1.4f, 0);
    }
}
