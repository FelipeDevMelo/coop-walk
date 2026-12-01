using Godot;

namespace CoopWalk.Fairies;

/// <summary>Who drives a fairy on this game instance.</summary>
public enum ControlRole
{
    Remote,      // Another peer drives her; we only receive her state
    LocalPlayer, // This instance's player drives her with input
    Bot,         // Nobody controls her; the host simulates her as a bot
}

/// <summary>
/// One of the four fairies. All four always exist on every peer (node name = fairy type).
/// Control can move between players and bots at runtime: the controlling peer has
/// network authority and replicates position, rotation and magic input; bots are simulated by the host.
/// A bot keeps whatever she was doing when her player left (standing on a plate, holding an object,
/// keeping her magic on), which is how fewer than four players can solve four-fairy puzzles.
/// </summary>
public partial class FairyCharacter : CharacterBody3D
{
    // Shared tuning (per-fairy values live in FairyStats)
    private const float Gravity = 20f;
    private const float FlyDrainPerSecond = 1f;
    private const float MagicDrainPerSecond = 0.5f;
    private const float ParkedMagicDrainPerSecond = 0.15f;
    private const float RechargePerSecond = 2f;
    private const float FlyAcceleration = 30f;
    private const float CarrySpeedFactor = 0.6f;

    // Bot following
    private const float FollowStopDistance = 2.2f;
    private const float StuckTeleportSeconds = 2.5f;
    private const float CatchUpDistance = 30f;

    /// <summary>Must be set before the node enters the tree.</summary>
    public FairyType Fairy { get; set; }

    /// <summary>Peer id controlling this fairy, or 0 when she is a bot.</summary>
    public long Controller { get; private set; }
    public bool IsBot => Controller == 0;

    /// <summary>Set by Main whenever control changes.</summary>
    public ControlRole Role { get; set; } = ControlRole.Remote;

    /// <summary>The local camera, used for camera-relative movement and aiming. Only set while LocalPlayer.</summary>
    public CameraRig Rig { get; set; }

    /// <summary>The local player's controls. Only set while LocalPlayer.</summary>
    public PlayerInput Controls { get; set; }

    /// <summary>Flower magic is on (held button). Replicated; the host applies the effect.</summary>
    [Export] public bool MagicActive { get; set; }

    /// <summary>World point the magic is aimed at. Replicated.</summary>
    [Export] public Vector3 MagicAim { get; set; }

    /// <summary>Heavy object this fairy is holding, if any. Set on every peer by Main.</summary>
    public HeavyObject Carrying { get; set; }

    /// <summary>Where this fairy reappears after falling: the group's last checkpoint. Set by Main.</summary>
    public Vector3 RespawnPoint { get; set; } = new(0, 1, 8);

    /// <summary>Host only: the fairy this bot follows, or null to wait in place. Set by Main each frame.</summary>
    public FairyCharacter FollowTarget { get; set; }

    /// <summary>Peer id of the player this bot follows (0 = waiting). Set on every peer by Main.</summary>
    public long FollowPeer { get; private set; }

    /// <summary>Short bot status for the name tag, e.g. "following Heavy". Set on every peer by Main.</summary>
    public void SetBotStatus(long followPeer, string status)
    {
        FollowPeer = followPeer;
        _botStatus = status;
        UpdateTag();
    }

    public FairyStats Stats => _stats;
    /// <summary>Flight/magic energy. Replicated, so the host knows it when the fairy becomes a bot.</summary>
    [Export]
    public float Energy
    {
        get => _energy;
        set => _energy = value;
    }
    public float Radius => 0.4f * _stats.Scale;
    public float BodyHeight => 1.8f * _stats.Scale;
    public Vector3 Forward => -GlobalBasis.Z;

    /// <summary>Heavy's magic is her strength (used through grabbing), not a channeled effect.</summary>
    public bool HasChanneledMagic => Fairy != FairyType.Heavy;

    private FairyStats _stats;
    private float _energy;
    private bool _jumpReleasedInAir;
    private bool _magicExhausted;
    private float _takeoffY;
    private float _stuckTime;
    private string _botStatus = "waiting";
    private bool _highlighted;
    private Label3D _tag;
    private OmniLight3D _light;
    private FairyModel _model;
    private Vector3 _lastPosition;
    private ulong _talkingUntil;
    private bool _talkingShown;

    public override void _Ready()
    {
        _stats = FairyCatalog.Get(Fairy);
        _energy = _stats.MaxEnergy;
        BuildBody();

        var config = new SceneReplicationConfig();
        foreach (var path in new[] { ":position", ":rotation", ":MagicActive", ":MagicAim", ":Energy" })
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

    /// <summary>Called when a voice packet from this fairy's player arrives; shows a talking marker briefly.</summary>
    public void MarkTalking() => _talkingUntil = Time.GetTicksMsec() + 300;

    public void SetHighlighted(bool on)
    {
        _highlighted = on;
        UpdateTag();
    }

    private void UpdateTag()
    {
        if (_tag == null) return;
        string text = $"{_stats.DisplayName} ({_stats.Flower})";
        if (IsBot) text += $"\n[bot: {_botStatus}]";
        if (_talkingShown) text = "(talking)\n" + text;
        _tag.Text = text;
        _tag.Modulate = _highlighted ? Colors.Yellow : Colors.White;
        _tag.FontSize = _highlighted ? 40 : 28;
    }

    /// <summary>Capsule collider plus the placeholder low-poly flower fairy model, scaled by fairy size.</summary>
    private void BuildBody()
    {
        float s = _stats.Scale;
        float radius = Radius;
        float height = BodyHeight;

        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = radius, Height = height },
            Position = new Vector3(0, height / 2, 0),
        });

        _model = new FairyModel { Fairy = Fairy, Scale = Vector3.One * s };
        AddChild(_model);
        _lastPosition = Position;

        if (_stats.Glows)
        {
            _light = new OmniLight3D
            {
                LightColor = new Color(1f, 0.95f, 0.8f),
                LightEnergy = 2f,
                OmniRange = 6f,
                Position = new Vector3(0, height * 0.6f, 0),
            };
            AddChild(_light);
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
        bool carrying = Carrying != null;

        // Flower magic: held button, drains energy. Bots keep their last state (parked magic).
        // Running out of energy locks the magic until the button is released, so it doesn't flicker.
        if (local)
        {
            bool held = Controls?.Held(GameAction.Magic) ?? false;
            if (!held) _magicExhausted = false;
            bool wants = HasChanneledMagic && held && !_magicExhausted && _energy > 0;
            MagicActive = wants;
            if (wants)
            {
                _energy = Mathf.Max(0, _energy - MagicDrainPerSecond * dt);
                MagicAim = Rig?.AimPoint ?? GlobalPosition;
                if (_energy <= 0) _magicExhausted = true;
            }
        }
        else if (MagicActive)
        {
            // A bot keeps her parked magic on, but it slowly runs out
            _energy = Mathf.Max(0, _energy - ParkedMagicDrainPerSecond * dt);
            if (_energy <= 0)
            {
                MagicActive = false;
                GD.Print($"{_stats.DisplayName}'s parked magic ran out");
            }
        }

        // Movement: players move relative to the camera. A waiting bot gets no input, so she stays
        // where she was left (e.g. on a plate); a following bot steers toward her leader.
        Vector3 dir;
        bool jumpHeld, jumpPressed;
        if (local)
        {
            var input = Controls?.Move() ?? Vector2.Zero;
            dir = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, Rig?.Yaw ?? 0f);
            jumpHeld = Controls?.Held(GameAction.Jump) ?? false;
            jumpPressed = Controls?.Consume(GameAction.Jump) ?? false;
        }
        else
        {
            dir = FollowSteering(out jumpPressed);
            jumpHeld = false;
        }

        // No jumping or flying while carrying something heavy
        if (carrying) { jumpHeld = false; jumpPressed = false; }

        float speed = _stats.Speed * (carrying ? CarrySpeedFactor : 1f);
        var vel = Velocity;
        vel.X = dir.X * speed;
        vel.Z = dir.Z * speed;
        if (IsOnFloor())
        {
            if (!MagicActive) _energy = Mathf.Min(_stats.MaxEnergy, _energy + RechargePerSecond * dt);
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

        if (!local) UnstickFollower(dir, dt);

        // Falling out of the world: only this fairy respawns, at the group's last checkpoint
        if (GlobalPosition.Y < -12)
        {
            GlobalPosition = RespawnPoint + new Vector3(((int)Fairy - 1.5f) * 1.5f, 0.5f, 0);
            Velocity = Vector3.Zero;
        }
    }

    /// <summary>
    /// Host only, for bots. Straight-line steering toward the leader (no pathfinding yet):
    /// walk until close enough, and hop when blocked by a wall.
    /// </summary>
    private Vector3 FollowSteering(out bool jump)
    {
        jump = false;
        if (FollowTarget == null) return Vector3.Zero;

        var to = FollowTarget.GlobalPosition - GlobalPosition;
        to.Y = 0;
        // Keep a little more room when carrying, so the object fits between carriers
        float stop = FollowStopDistance + (Carrying != null ? Carrying.Size : 0f);
        if (to.Length() <= stop) return Vector3.Zero;

        jump = IsOnFloor() && IsOnWall();
        return to.Normalized();
    }

    /// <summary>
    /// Host only, for bots. Without pathfinding a follower can get stuck (walls, ledges the leader
    /// flew up to), so after a short time stuck, or when far behind, she catches up behind the leader.
    /// </summary>
    private void UnstickFollower(Vector3 dir, float dt)
    {
        if (FollowTarget == null || Carrying != null) { _stuckTime = 0; return; }

        float distance = GlobalPosition.DistanceTo(FollowTarget.GlobalPosition);
        var real = GetRealVelocity();
        bool trying = dir != Vector3.Zero;
        bool barelyMoving = new Vector2(real.X, real.Z).Length() < 0.5f;
        _stuckTime = trying && barelyMoving ? _stuckTime + dt : 0;

        if (_stuckTime > StuckTeleportSeconds || distance > CatchUpDistance)
        {
            GlobalPosition = FollowTarget.GlobalPosition - FollowTarget.Forward * 1.5f + Vector3.Up * 0.5f;
            Velocity = Vector3.Zero;
            _stuckTime = 0;
            GD.Print($"{_stats.DisplayName} caught up with {FollowTarget.Stats.DisplayName}");
        }
    }

    public override void _Process(double delta)
    {
        // Animate from observed motion, so remote fairies animate too
        float dt = Mathf.Max((float)delta, 0.0001f);
        var motion = (GlobalPosition - _lastPosition) / dt;
        _lastPosition = GlobalPosition;
        bool airborne = Mathf.Abs(motion.Y) > 0.4f || (Role != ControlRole.Remote && !IsOnFloor());
        _model?.Animate(dt, airborne, new Vector2(motion.X, motion.Z).Length());

        bool talking = Time.GetTicksMsec() < _talkingUntil;
        if (talking != _talkingShown)
        {
            _talkingShown = talking;
            UpdateTag();
        }

        // Lantern shines brighter while her magic is on (visible on every peer)
        if (_light != null)
        {
            float range = MagicActive ? 12f : 6f;
            _light.OmniRange = Mathf.MoveToward(_light.OmniRange, range, 20f * (float)delta);
            _light.LightEnergy = MagicActive ? 4f : 2f;
        }
    }
}
