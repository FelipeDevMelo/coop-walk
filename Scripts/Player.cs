using Godot;

namespace CoopWalk;

/// <summary>Who drives a fairy on this game instance.</summary>
public enum ControlRole
{
    Remote,      // Another peer drives her; we only receive her position
    LocalPlayer, // This instance's player drives her with input
    Bot,         // Nobody controls her; the host simulates her as a bot
}

/// <summary>
/// One of the four fairies. All four always exist on every peer (node name = fairy type).
/// Control can move between players and bots at runtime: the controlling peer has
/// network authority and replicates position/rotation; bots are simulated by the host.
/// Stats come from the fairy type.
/// </summary>
public partial class Player : CharacterBody3D
{
    // Shared tuning (per-fairy values live in FairyStats)
    private const float Gravity = 20f;
    private const float FlyDrainPerSecond = 1f;
    private const float RechargePerSecond = 2f;
    private const float FlyAcceleration = 30f;

    /// <summary>Must be set before the node enters the tree.</summary>
    public FairyType Fairy { get; set; }

    /// <summary>Peer id controlling this fairy, or 0 when she is a bot.</summary>
    public long Controller { get; private set; }
    public bool IsBot => Controller == 0;

    /// <summary>Set by Main whenever control changes.</summary>
    public ControlRole Role { get; set; } = ControlRole.Remote;

    /// <summary>The local camera, used for camera-relative movement. Only set while LocalPlayer.</summary>
    public CameraRig Rig { get; set; }

    public FairyStats Stats => _stats;
    public float Energy => _energy;

    private FairyStats _stats;
    private float _energy;
    private bool _jumpReleasedInAir;
    private float _takeoffY;
    private bool _highlighted;
    private Label3D _tag;

    public override void _Ready()
    {
        _stats = Fairies.Get(Fairy);
        _energy = _stats.MaxEnergy;
        BuildBody();

        var config = new SceneReplicationConfig();
        foreach (var path in new[] { ":position", ":rotation" })
        {
            config.AddProperty(path);
            config.PropertySetReplicationMode(path, SceneReplicationConfig.ReplicationMode.Always);
        }
        AddChild(new MultiplayerSynchronizer { Name = "Sync", ReplicationConfig = config });

        SetController(0);
    }

    /// <summary>Give this fairy to a peer (or to the bots with 0). Must be applied on every peer.</summary>
    public void SetController(long peer)
    {
        Controller = peer;
        // Bots are simulated by the host (peer 1). Recursive, so the synchronizer follows.
        SetMultiplayerAuthority(peer == 0 ? 1 : (int)peer, true);
        UpdateTag();
    }

    public void SetHighlighted(bool on)
    {
        _highlighted = on;
        UpdateTag();
    }

    private void UpdateTag()
    {
        if (_tag == null) return;
        string text = $"{_stats.DisplayName} ({_stats.Flower})";
        if (IsBot) text += "\n[bot]";
        _tag.Text = text;
        _tag.Modulate = _highlighted ? Colors.Yellow : Colors.White;
        _tag.FontSize = _highlighted ? 60 : 48;
    }

    /// <summary>Placeholder body: a capsule sized and colored by fairy type.</summary>
    private void BuildBody()
    {
        float s = _stats.Scale;
        float radius = 0.4f * s;
        float height = 1.8f * s;

        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = radius, Height = height },
            Position = new Vector3(0, height / 2, 0),
        });

        var mat = new StandardMaterial3D { AlbedoColor = _stats.Color };
        if (_stats.Glows)
        {
            mat.EmissionEnabled = true;
            mat.Emission = _stats.Color;
            mat.EmissionEnergyMultiplier = 1.5f;
        }
        AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = radius, Height = height },
            MaterialOverride = mat,
            Position = new Vector3(0, height / 2, 0),
        });

        // "Nose" marks the facing direction (-Z)
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.2f, 0.2f, 0.4f) * s },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.White },
            Position = new Vector3(0, height * 0.78f, -radius - 0.1f * s),
        });

        if (_stats.Glows)
        {
            AddChild(new OmniLight3D
            {
                LightColor = new Color(1f, 0.95f, 0.8f),
                LightEnergy = 2f,
                OmniRange = 8f,
                Position = new Vector3(0, height * 0.6f, 0),
            });
        }

        // Name tag, so players can tell the fairies apart in the prototype
        _tag = new Label3D
        {
            PixelSize = 0.01f,
            Position = new Vector3(0, height + 0.5f, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
        };
        AddChild(_tag);
    }

    public override void _PhysicsProcess(double delta)
    {
        // Remote fairies are moved only by incoming sync data
        if (Role == ControlRole.Remote) return;

        float dt = (float)delta;
        bool local = Role == ControlRole.LocalPlayer;

        // Movement is relative to where the camera is looking. Bots get no input, so they
        // stay where they were left (e.g. still standing on a plate) and only obey gravity.
        var input = local
            ? Input.GetVector(InputSetup.MoveLeft, InputSetup.MoveRight, InputSetup.MoveForward, InputSetup.MoveBack)
            : Vector2.Zero;
        float yaw = Rig?.Yaw ?? 0f;
        var dir = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, yaw);

        var vel = Velocity;
        vel.X = dir.X * _stats.Speed;
        vel.Z = dir.Z * _stats.Speed;

        bool jumpHeld = local && Input.IsActionPressed(InputSetup.Jump);
        bool jumpPressed = local && Input.IsActionJustPressed(InputSetup.Jump);
        if (IsOnFloor())
        {
            _energy = Mathf.Min(_stats.MaxEnergy, _energy + RechargePerSecond * dt);
            _jumpReleasedInAir = false;
            _takeoffY = GlobalPosition.Y;
            vel.Y = jumpPressed ? _stats.JumpVelocity : 0;
        }
        else
        {
            if (!jumpHeld) _jumpReleasedInAir = true;

            // Press jump again in the air and hold it to fly while energy lasts.
            // Above the fairy's max flight height (measured from takeoff) she only hovers.
            if (jumpHeld && _jumpReleasedInAir && _energy > 0)
            {
                bool belowCeiling = GlobalPosition.Y - _takeoffY < _stats.MaxFlyHeight;
                float targetRise = belowCeiling ? _stats.FlyRiseSpeed : 0f;
                vel.Y = Mathf.MoveToward(vel.Y, targetRise, FlyAcceleration * dt);
                _energy = Mathf.Max(0, _energy - FlyDrainPerSecond * dt);
            }
            else
            {
                vel.Y -= Gravity * dt;
            }
        }
        Velocity = vel;
        MoveAndSlide();

        if (dir != Vector3.Zero)
        {
            float target = Mathf.Atan2(-dir.X, -dir.Z);
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, target, 12f * dt), 0);
        }

        if (Position.Y < -10) Position = new Vector3(0, 2, 8);
    }
}
