using Godot;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// Where an area's sprout is planted, at the foot of the Mother Tree. Once the group holds a sprout,
/// any fairy stepping here plants it. The host decides and replicates it. Origin at floor level.
/// </summary>
public partial class PlantingSpot : Area3D, IHostSimulated, IKept
{
    /// <summary>Raised on every peer when the sprout is planted.</summary>
    public event System.Action PlantedSprout;

    /// <summary>True on the host.</summary>
    public bool Simulate { get; set; }

    private bool _planted;
    private bool _waiting;
    private OmniLight3D _beacon; // lit while the group carries a sprout to plant
    private Node3D _sapling;

    [Export]
    public bool Planted
    {
        get => _planted;
        set
        {
            if (_planted || !value) return;
            _planted = true;
            Show();
            GD.Print("Sprout planted");
            PlantedSprout?.Invoke();
        }
    }

    /// <summary>The group now carries a sprout.</summary>
    public void Await()
    {
        _waiting = true;
        Show();
    }

    public int Kept { get => Planted ? 1 : 0; set => Planted = value != 0; }

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.5f, Height = 2f }, Position = new Vector3(0, 1, 0) });
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 1.4f, BottomRadius = 1.6f, Height = 0.15f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.2f, 0.12f) },
            Position = new Vector3(0, 0.07f, 0),
        });

        var green = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.45f, 0.95f, 0.45f),
            EmissionEnabled = true,
            Emission = new Color(0.3f, 0.9f, 0.3f),
        };
        _sapling = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.4f, Height = 1.2f, RadialSegments = 6 },
            MaterialOverride = green,
            Position = new Vector3(0, 0.75f, 0),
        };
        AddChild(_sapling);

        _beacon = new OmniLight3D
        {
            LightColor = new Color(0.6f, 1f, 0.5f), LightEnergy = 3f, OmniRange = 7f, Position = new Vector3(0, 1.2f, 0),
        };
        AddChild(_beacon);
        Show();
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Planted"));
    }

    private new void Show()
    {
        if (_beacon == null) return;
        _sapling.Visible = _planted;
        _beacon.Visible = _waiting && !_planted;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Simulate && _waiting && !_planted && GetOverlappingBodies().Any(b => b is FairyCharacter)) Planted = true;
    }
}
