using Godot;

namespace CoopWalk.Magic;

/// <summary>
/// Small's magic: a swarm of small animals (fireflies, butterflies) that flies where she aims.
/// It passes through walls and bars, so it can reach switches the fairies cannot.
/// The host steers it; position and active state are replicated.
/// </summary>
public partial class Swarm : Area3D
{
    private const float Speed = 10f;
    private const int Count = 7;

    private bool _active;
    private Node3D _visual;
    private float _spin;

    [Export]
    public bool Active
    {
        get => _active;
        set
        {
            if (_active == value) return;
            _active = value;
            if (_visual != null) _visual.Visible = value;
            GD.Print($"Swarm {(value ? "out" : "back")}");
        }
    }

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.8f } });

        _visual = new Node3D { Visible = _active };
        AddChild(_visual);
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.9f, 0.4f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.85f, 0.3f),
            EmissionEnergyMultiplier = 3f,
        };
        for (int i = 0; i < Count; i++)
        {
            float a = Mathf.Tau * i / Count;
            _visual.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.08f, Height = 0.16f },
                MaterialOverride = mat,
                Position = new Vector3(Mathf.Cos(a) * 0.6f, Mathf.Sin(a * 2) * 0.2f, Mathf.Sin(a) * 0.6f),
            });
        }
        _visual.AddChild(new OmniLight3D { LightColor = new Color(1f, 0.85f, 0.4f), LightEnergy = 1f, OmniRange = 3f });

        var config = new SceneReplicationConfig();
        foreach (var path in new[] { ":position", ":Active" })
        {
            config.AddProperty(path);
            config.PropertySetReplicationMode(path, SceneReplicationConfig.ReplicationMode.Always);
        }
        AddChild(new MultiplayerSynchronizer { Name = "Sync", ReplicationConfig = config });
    }

    /// <summary>Host only: move toward the target (or back to Small when inactive).</summary>
    public void Steer(Vector3 target, bool active, float dt)
    {
        Active = active;
        GlobalPosition = active ? GlobalPosition.MoveToward(target, Speed * dt) : target;
    }

    public override void _Process(double delta)
    {
        _spin += (float)delta * 3f;
        _visual.Rotation = new Vector3(0, _spin, 0);
    }
}
