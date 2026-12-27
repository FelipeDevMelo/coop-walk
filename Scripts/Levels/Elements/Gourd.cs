using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A water gourd hanging from a branch on a cord. It breaks and pours on whoever stands below, either
/// pulled over by the frog's tongue or hit by something thrown: a harmless first try of both. Nothing
/// depends on it, so it is not saved. Origin where the cord is tied; the gourd swings toward local +Z.
/// The host replicates <see cref="Tip"/> and <see cref="Broken"/>.
/// </summary>
public partial class Gourd : TongueTarget, IHostSimulated, IBreakable
{
    [Export] public float CordLength { get; set; } = 3f;

    /// <summary>0 = hanging still, 1 = upside down, where it breaks.</summary>
    [Export] public float Tip { get; set; }

    [Export]
    public bool Broken
    {
        get => _broken;
        set
        {
            if (value == _broken) return;
            _broken = value;
            if (_gourd == null) return;
            Apply();
            if (!value) return;
            _water.Restart();
            _shards.Restart();
            GD.Print($"{Name} breaks");
        }
    }

    public bool Simulate { get; set; }
    public bool ReturnsStone => false;
    public override bool Gone => _broken;
    public override Vector3 GrabPoint => _gourd.GlobalPosition;
    public override bool Catches(Vector3 point) => point.DistanceTo(GrabPoint) < 1.6f;

    private const float Belly = 0.6f, Neck = 0.38f, NeckAt = 0.75f;
    private const float CaughtTip = 0.22f;
    private const float HitMargin = 0.35f; // covers the distance a projectile travels between checks

    private bool _broken;
    private CollisionShape3D[] _shapes;
    private Node3D _swing;
    private Node3D _gourd;
    private CpuParticles3D _water, _shards;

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
        _gourd.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = Belly, Height = Belly * 2 }, MaterialOverride = shell });
        _gourd.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = Neck, Height = Neck * 2 },
            MaterialOverride = shell,
            Position = new Vector3(0, NeckAt, 0),
        });
        AddKnot(_gourd, new Vector3(0, 0.95f, 0), 0.9f);
        // Solid, or the crosshair would see through it and the tongue could never land on it
        var body = new AnimatableBody3D { SyncToPhysics = false };
        _shapes = new[]
        {
            new CollisionShape3D { Shape = new SphereShape3D { Radius = Belly } },
            new CollisionShape3D { Shape = new SphereShape3D { Radius = Neck }, Position = new Vector3(0, NeckAt, 0) },
        };
        foreach (var shape in _shapes) body.AddChild(shape);
        _gourd.AddChild(body);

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
        _shards = new CpuParticles3D
        {
            Emitting = false, OneShot = true, Amount = 14, Lifetime = 1.2f, Explosiveness = 1f,
            Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.06f, 0.24f), Material = shell },
            Direction = Vector3.Up, Spread = 120, InitialVelocityMin = 2f, InitialVelocityMax = 5f, Gravity = new Vector3(0, -14, 0),
            AngleMin = 0, AngleMax = 360, AngularVelocityMin = -300, AngularVelocityMax = 300,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.4f,
        };
        AddChild(_shards);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":Tip", ":Broken"));
        Apply();
    }

    public override void Step(bool held, bool reeling, float dt)
    {
        // Reeling tips it toward the frog; just caught, it already leans that way; let go (or broken), it swings back
        if (reeling && !_broken) Tip = Mathf.MoveToward(Tip, 1f, 1.6f * dt);
        else if (held && !_broken) Tip = Mathf.Max(Tip, Mathf.MoveToward(Tip, CaughtTip, 1.2f * dt));
        else if (!held || _broken) Tip = Mathf.MoveToward(Tip, 0f, 0.7f * dt);
        if (Tip >= 1f) Broken = true;
    }

    public bool IsHitBy(Vector3 point, float radius) =>
        point.DistanceTo(GrabPoint) < Belly + radius + HitMargin ||
        point.DistanceTo(_gourd.ToGlobal(new Vector3(0, NeckAt, 0))) < Neck + radius + HitMargin;

    /// <summary>Broken, only the cord is left.</summary>
    private void Apply()
    {
        _gourd.Visible = !_broken;
        foreach (var shape in _shapes) shape.SetDeferred(CollisionShape3D.PropertyName.Disabled, _broken);
    }

    public override void _Process(double delta)
    {
        // Straining against the cord while something holds it
        float strain = Tip > 0.01f ? Mathf.Sin(Time.GetTicksMsec() / 1000f * 22f) * 0.035f : 0f;
        _swing.Rotation = new Vector3(-Tip * 0.7f, 0, strain);
        _gourd.Rotation = new Vector3(-Tip * 2.6f, 0, 0);
        _water.GlobalPosition = _shards.GlobalPosition = _gourd.GlobalPosition;
    }
}
