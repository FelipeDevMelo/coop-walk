using Godot;

namespace CoopWalk;

/// <summary>
/// Swift's magic target: a seed that grows into a climbable plant while she channels her magic at it.
/// It keeps its height when she stops. The host grows it and replicates the height.
/// </summary>
public partial class GrowPlant : StaticBody3D
{
    public const float MaxHeight = 5f;
    public const float GrowSpeed = 2f;
    private const float MinHeight = 0.1f;
    private const float Width = 1.3f;

    private float _height = MinHeight;
    private BoxShape3D _shape;
    private BoxMesh _mesh;
    private CollisionShape3D _shapeNode;
    private MeshInstance3D _meshNode;
    private Label3D _tag;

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
        _shape = new BoxShape3D();
        _shapeNode = new CollisionShape3D { Shape = _shape };
        AddChild(_shapeNode);
        _mesh = new BoxMesh();
        _meshNode = new MeshInstance3D
        {
            Mesh = _mesh,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.6f, 0.25f) },
        };
        AddChild(_meshNode);
        _tag = new Label3D
        {
            Text = "Seed\n(Swift's magic)",
            PixelSize = 0.01f,
            FontSize = 44,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
        };
        AddChild(_tag);
        ApplyHeight();

        var config = new SceneReplicationConfig();
        config.AddProperty(":Height");
        config.PropertySetReplicationMode(":Height", SceneReplicationConfig.ReplicationMode.OnChange);
        AddChild(new MultiplayerSynchronizer { Name = "Sync", ReplicationConfig = config });
    }

    /// <summary>Host only.</summary>
    public void Grow(float dt) => Height += GrowSpeed * dt;

    private void ApplyHeight()
    {
        if (_shape == null) return;
        var size = new Vector3(Width, _height, Width);
        _shape.Size = size;
        _mesh.Size = size;
        _shapeNode.Position = new Vector3(0, _height / 2, 0);
        _meshNode.Position = new Vector3(0, _height / 2, 0);
        _tag.Position = new Vector3(0, _height + 0.6f, 0);
    }
}
