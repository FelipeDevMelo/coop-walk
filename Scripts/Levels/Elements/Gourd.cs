using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A water gourd hanging from a branch on a cord. The frog's tongue tips it over and it pours on
/// whoever stands below: a harmless first try of the tongue. Origin where the cord is tied; the
/// gourd swings toward local +Z. The host replicates <see cref="Tip"/> and <see cref="Splashes"/>.
/// </summary>
public partial class Gourd : TongueTarget, IHostSimulated
{
    [Export] public float CordLength { get; set; } = 3f;

    /// <summary>0 = hanging still, 1 = upside down, pouring.</summary>
    [Export] public float Tip { get; set; }

    /// <summary>Counts every pour; each change splashes on every peer.</summary>
    [Export]
    public int Splashes
    {
        get => _splashes;
        set
        {
            if (value == _splashes) return;
            _splashes = value;
            if (_water == null) return;
            _water.Restart();
            GD.Print($"{Name} splashes");
        }
    }

    public bool Simulate { get; set; }
    public override Vector3 GrabPoint => _gourd.GlobalPosition;
    public override bool Catches(Vector3 point) => point.DistanceTo(GrabPoint) < 1.6f;

    private int _splashes;
    private bool _poured;
    private Node3D _swing;
    private Node3D _gourd;
    private CpuParticles3D _water;

    public override void _Ready()
    {
        var shell = new StandardMaterial3D { AlbedoColor = new Color("A8823F"), Roughness = 0.8f };
        _swing = new Node3D();
        AddChild(_swing);
        _swing.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = CordLength, RadialSegments = 4 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("6E604A") },
            Position = new Vector3(0, -CordLength / 2, 0),
        });
        _gourd = new Node3D { Position = new Vector3(0, -CordLength - 0.6f, 0) };
        _swing.AddChild(_gourd);
        _gourd.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.6f, Height = 1.2f }, MaterialOverride = shell });
        _gourd.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.38f, Height = 0.76f },
            MaterialOverride = shell,
            Position = new Vector3(0, 0.75f, 0),
        });
        AddKnot(_gourd, new Vector3(0, 0.95f, 0), 0.9f);
        _water = new CpuParticles3D
        {
            Emitting = false,
            OneShot = true,
            Amount = 90,
            Lifetime = 1.4f,
            Explosiveness = 0.15f,
            Mesh = new SphereMesh
            {
                Radius = 0.07f, Height = 0.14f, RadialSegments = 4, Rings = 2,
                Material = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.55f, 0.75f, 0.95f, 0.8f),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    EmissionEnabled = true, Emission = new Color("4F7FA8"),
                },
            },
            Direction = Vector3.Down,
            Spread = 18,
            InitialVelocityMin = 1f,
            InitialVelocityMax = 3f,
            Gravity = new Vector3(0, -14, 0),
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.25f,
        };
        AddChild(_water);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":Tip", ":Splashes"));
    }

    public override void Step(bool held, bool reeling, float dt)
    {
        // Reeling tips it toward the frog; just held, it stays tipped; let go, it swings back
        if (reeling) Tip = Mathf.MoveToward(Tip, 1f, 1.6f * dt);
        else if (!held) Tip = Mathf.MoveToward(Tip, 0f, 0.7f * dt);
        if (Tip >= 1f && !_poured)
        {
            _poured = true;
            Splashes++;
        }
        else if (Tip < 0.3f) _poured = false;
    }

    public override void _Process(double delta)
    {
        _swing.Rotation = new Vector3(-Tip * 0.7f, 0, 0);
        _gourd.Rotation = new Vector3(-Tip * 2.6f, 0, 0);
        _water.GlobalPosition = _gourd.GlobalPosition;
    }
}
