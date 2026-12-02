using Godot;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// The reward at the end of an area: a magic sprout that the fairies bring back to the hub.
/// Any fairy touching it collects it for the group. The host decides and replicates it.
/// </summary>
public partial class Sprout : Area3D
{
    /// <summary>Raised on every peer when the sprout is collected.</summary>
    public event System.Action Collected;

    /// <summary>True on the host.</summary>
    public bool Simulate { get; set; }

    private bool _collected;
    private Node3D _visual;
    private float _spin;

    [Export]
    public bool IsCollected
    {
        get => _collected;
        set
        {
            if (_collected || !value) return;
            _collected = true;
            if (_visual != null) _visual.Visible = false;
            GD.Print($"{Name} collected");
            Collected?.Invoke();
        }
    }

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.9f }, Position = new Vector3(0, 0.6f, 0) });

        _visual = new Node3D();
        AddChild(_visual);
        var green = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.45f, 0.95f, 0.45f),
            EmissionEnabled = true,
            Emission = new Color(0.3f, 0.9f, 0.3f),
            EmissionEnergyMultiplier = 1.5f,
        };
        _visual.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.05f, Height = 0.6f, RadialSegments = 6 },
            MaterialOverride = green,
            Position = new Vector3(0, 0.3f, 0),
        });
        foreach (float side in new[] { -1f, 1f })
        {
            _visual.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = green,
                Scale = new Vector3(0.3f, 0.04f, 0.16f),
                Position = new Vector3(side * 0.15f, 0.62f, 0),
                Rotation = new Vector3(0, 0, side * 0.4f),
            });
        }
        _visual.AddChild(new OmniLight3D { LightColor = new Color(0.5f, 1f, 0.5f), LightEnergy = 1.5f, OmniRange = 4f, Position = new Vector3(0, 0.6f, 0) });
        var sign = WorldLabels.Sign("Sprout", 40);
        sign.Position = new Vector3(0, 1.3f, 0);
        _visual.AddChild(sign);

        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":IsCollected"));
    }

    public override void _Process(double delta)
    {
        _spin += (float)delta;
        _visual.Rotation = new Vector3(0, _spin, 0);
        _visual.Position = new Vector3(0, Mathf.Sin(_spin * 2f) * 0.1f, 0);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Simulate && !_collected && GetOverlappingBodies().Any(b => b is FairyCharacter)) IsCollected = true;
    }
}
