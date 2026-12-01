using Godot;

namespace CoopWalk;

/// <summary>
/// Lantern's magic target: a platform that only exists while her light reveals it.
/// Hidden, it is a faint ghost with no collision; revealed, it is solid and visible.
/// The host decides the state and replicates it.
/// </summary>
public partial class HiddenPlatform : StaticBody3D
{
    public Vector3 Size { get; set; } = new(1.6f, 0.3f, 1.6f);

    private bool _revealed;
    private CollisionShape3D _shapeNode;
    private StandardMaterial3D _mat;

    [Export]
    public bool Revealed
    {
        get => _revealed;
        set
        {
            if (_revealed == value) return;
            _revealed = value;
            ApplyState();
            GD.Print($"{Name} {(value ? "revealed" : "hidden")}");
        }
    }

    public override void _Ready()
    {
        _shapeNode = new CollisionShape3D { Shape = new BoxShape3D { Size = Size } };
        AddChild(_shapeNode);
        _mat = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = new Color(0.6f, 0.9f, 1f),
        };
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = Size }, MaterialOverride = _mat });
        ApplyState();

        var config = new SceneReplicationConfig();
        config.AddProperty(":Revealed");
        config.PropertySetReplicationMode(":Revealed", SceneReplicationConfig.ReplicationMode.OnChange);
        AddChild(new MultiplayerSynchronizer { Name = "Sync", ReplicationConfig = config });
    }

    private void ApplyState()
    {
        if (_mat == null) return;
        _shapeNode.SetDeferred(CollisionShape3D.PropertyName.Disabled, !_revealed);
        _mat.AlbedoColor = _revealed ? new Color(0.7f, 0.95f, 1f, 0.9f) : new Color(0.7f, 0.95f, 1f, 0.06f);
        _mat.EmissionEnergyMultiplier = _revealed ? 0.8f : 0f;
    }
}
