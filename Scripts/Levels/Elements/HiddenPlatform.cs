using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// Lantern's magic target: a platform that only exists while her light reveals it.
/// Hidden, it is a faint ghost with no collision; revealed, it is solid and visible.
/// When the light leaves it stays solid for a moment, blinking before it goes.
/// The host decides the state and replicates it; every peer animates the blink.
/// </summary>
public partial class HiddenPlatform : StaticBody3D
{
    /// <summary>How long the platform stays solid after the light leaves.</summary>
    public const float LingerSeconds = 1.5f;
    /// <summary>The last part of the linger, in which it blinks.</summary>
    public const float BlinkSeconds = 0.7f;
    private const ulong BlinkIntervalMsec = 120;

    [Export] public Vector3 Size { get; set; } = new(1.6f, 0.3f, 1.6f);

    /// <summary>Looks like a giant water lily pad, Lantern's own flower, instead of a slab.</summary>
    [Export] public bool Round { get; set; }

    private bool _revealed;
    private float _linger;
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

    /// <summary>About to vanish: blinks, but is still solid. Replicated.</summary>
    [Export] public bool Fading { get; set; }

    /// <summary>Host only, every physics frame: whether the light reaches the platform now.</summary>
    public void SetLit(bool lit, float dt)
    {
        if (lit)
        {
            _linger = LingerSeconds;
            Fading = false;
            Revealed = true;
        }
        else if (Revealed)
        {
            _linger -= dt;
            Fading = _linger <= BlinkSeconds;
            if (_linger <= 0) Revealed = Fading = false;
        }
    }

    /// <summary>Closest point of the platform to a world position, so large platforms reveal by their edge.</summary>
    public Vector3 ClosestPointTo(Vector3 world)
    {
        var half = Size / 2;
        var xform = IsInsideTree() ? GlobalTransform : Transform;
        return xform * (xform.AffineInverse() * world).Clamp(-half, half);
    }

    public override void _Process(double delta)
    {
        if (!_revealed) return;
        bool dim = Fading && Time.GetTicksMsec() / BlinkIntervalMsec % 2 == 0;
        _mat.AlbedoColor = new Color(0.7f, 0.95f, 1f, dim ? 0.25f : 0.9f);
        _mat.EmissionEnergyMultiplier = dim ? 0.1f : 0.8f;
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
        if (Round) BuildPad();
        else AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = Size }, MaterialOverride = _mat });
        ApplyState();

        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Revealed", ":Fading"));
    }

    /// <summary>A flat leaf with the raised rim of a vitoria-regia, a little wider than the box so its corners do not stick out much.</summary>
    private void BuildPad()
    {
        float radius = Size.X * 0.6f;
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius * 0.9f, Height = 0.14f, RadialSegments = 28 },
            MaterialOverride = _mat, Position = Vector3.Up * (Size.Y / 2 - 0.07f),
        });
        AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = radius - 0.08f, OuterRadius = radius + 0.08f, Rings = 28, RingSegments = 8 },
            MaterialOverride = _mat, Position = Vector3.Up * (Size.Y / 2 + 0.06f), Scale = new Vector3(1, 1.8f, 1),
        });
    }

    private void ApplyState()
    {
        if (_mat == null) return;
        _shapeNode.SetDeferred(CollisionShape3D.PropertyName.Disabled, !_revealed);
        _mat.AlbedoColor = _revealed ? new Color(0.7f, 0.95f, 1f, 0.9f) : new Color(0.7f, 0.95f, 1f, 0.06f);
        _mat.EmissionEnergyMultiplier = _revealed ? 0.8f : 0f;
    }
}
