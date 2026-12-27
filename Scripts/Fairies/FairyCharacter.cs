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
/// Control can move between players and bots at runtime: the controlling player's machine has
/// network authority and replicates position, rotation and magic input; bots are simulated by the host.
/// A bot keeps whatever she was doing when her player left (standing on a plate, holding an object,
/// keeping her magic on), which is how fewer than four players can solve four-fairy puzzles.
/// </summary>
public partial class FairyCharacter : CharacterBody3D
{
    public const string Group = "fairies";

    // Shared tuning (per-fairy values live in FairyStats)
    private const float CarrySpeedFactor = 0.6f;
    private const float RideSpeed = 8f;
    private const float RideJumpVelocity = 15f;
    private const float SaddleHeight = 0.5f;

    /// <summary>Must be set before the node enters the tree.</summary>
    public FairyType Fairy { get; set; }

    /// <summary>Id of the player controlling this fairy (see <see cref="PlayerId"/>), or 0 when she is a bot.</summary>
    public long Controller { get; private set; }
    public bool IsBot => Controller == 0;

    /// <summary>The controlling player's name, shown over her (empty for a bot). Set by PlayerNames.</summary>
    public string PlayerName
    {
        get => _playerName;
        set { _playerName = value; UpdateTag(); }
    }
    private string _playerName = "";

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

    /// <summary>The fairy Heavy holds in her arms (Small), if any. Like a carried stone, it keeps Heavy on the ground.</summary>
    public FairyCharacter Holding { get; set; }

    /// <summary>Heavy is stuck to a marked wall. Replicated; others can land on her.</summary>
    [Export] public bool Clinging { get; set; }

    /// <summary>Heavy is hanging on a rope. Replicated; the host pulls the rope down.</summary>
    [Export] public bool Hanging { get; set; }

    /// <summary>Thrown and still in the air, with no control. Replicated.</summary>
    [Export] public bool Launched { get; set; }

    /// <summary>Small's frog is reeling its stuck tongue in. Replicated.</summary>
    [Export] public bool Reeling { get; set; }

    /// <summary>Local only: the frog's tongue tip while it flies out or snaps back.</summary>
    public Vector3? TongueTip => _magic.TongueTip;
    public float TongueReach => _magic.TongueReach;

    /// <summary>The animal Small is riding (index in the level), or -1. Replicated.</summary>
    [Export] public int Riding { get; set; } = -1;

    /// <summary>The fairy holding this one, if any. Set on every peer by the StrengthSystem.</summary>
    public FairyCharacter HeldBy { get; set; }

    /// <summary>Where this fairy reappears after falling: the group's last checkpoint. Set by Main.</summary>
    public Vector3 RespawnPoint { get; set; } = new(0, 1, 8);

    /// <summary>Host only: the fairy this bot follows, or null to wait in place. Set by Main each frame.</summary>
    public FairyCharacter FollowTarget { get; set; }

    /// <summary>Id of the player this bot follows (0 = waiting). Set on every peer by the roster.</summary>
    public long FollowPlayer { get; set; }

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

    /// <summary>Only Swift and Lantern channel their magic; the others use the button differently.</summary>
    public bool HasChanneledMagic => Fairy is FairyType.Swift or FairyType.Lantern;

    private FairyStats _stats;
    private float _energy;
    private readonly FairyMagic _magic = new();
    private CollisionShape3D _saddle;
    private readonly FairyFlight _flight = new();
    private readonly BotFollower _follower = new();
    private readonly FairySpecialMoves _special = new();
    private CollisionShape3D _perch;

    /// <summary>Host only: what this bot's mind asks of her this frame (see BotMind).</summary>
    public BotIntent Intent { get; } = new();

    /// <summary>The bot's thought bubble (replicated).</summary>
    public BotEmote Emote { get; private set; }

    /// <summary>Walkable map the following bot uses to go around obstacles (set by the roster).</summary>
    public BotNavigation Navigation { get; set; }
    private bool _highlighted;
    private Label3D _tag;
    private OmniLight3D _light;
    private FairyModel _model;
    private float _modelScale = 1f;
    private Vector3 _lastPosition;
    private ulong _talkingUntil;
    private Sprite3D _voiceIcon;

    public override void _Ready()
    {
        AddToGroup(Group);
        _stats = FairyCatalog.Get(Fairy);
        _energy = _stats.MaxEnergy;
        BuildBody();

        AddChild(_sync);
        SetController(0, 0);
    }

    /// <summary>How many times this fairy has changed hands (see <see cref="FairySync"/>).</summary>
    public int OwnershipEpoch => _sync.Epoch;
    private readonly FairySync _sync = new() { Name = "Sync" };

    /// <summary>Give this fairy to a player (or to the bots with 0). Must be applied on every peer.</summary>
    public void SetController(long player, int epoch)
    {
        Controller = player;
        _sync.SetEpoch(epoch);
        // Bots are simulated by the host (peer 1). Recursive, so the synchronizer follows.
        SetMultiplayerAuthority(player == 0 ? 1 : (int)PlayerId.PeerOf(player), true);
        UpdateTag();
    }

    /// <summary>Called when a voice packet from this fairy's player arrives; shows a voice icon briefly.</summary>
    public void MarkTalking() => _talkingUntil = Time.GetTicksMsec() + 300;

    /// <summary>Call only where this fairy is simulated.</summary>
    public void Launch(Vector3 velocity)
    {
        Velocity = velocity;
        Launched = true;
        _special.StartFlight();
    }

    public void FaceDirection(Vector3 dir) => Rotation = new Vector3(0, Mathf.Atan2(-dir.X, -dir.Z), 0);

    public void SetHighlighted(bool on)
    {
        _highlighted = on;
        UpdateTag();
    }

    private void UpdateTag()
    {
        if (_tag == null) return;
        _tag.Text = IsBot ? _stats.DisplayName : _playerName;
        _tag.Modulate = _highlighted ? UiTheme.Gold : UiTheme.Cream;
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

        if (Fairy == FairyType.Heavy)
        {
            // A flat ledge on her head while she clings, so others can land on her and recharge
            _perch = new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(1.4f, 0.15f, 1.1f) },
                Position = new Vector3(0, height - 0.07f, 0.3f), // behind her: the wall is in front
                Disabled = true,
            };
            AddChild(_perch);
        }

        if (Fairy == FairyType.Small)
        {
            // Mounted she is as big as the animal, so the small gaps are closed to her
            _saddle = new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(1f, 1.3f, 1f) },
                Position = new Vector3(0, 0.85f, 0),
                Disabled = true,
            };
            AddChild(_saddle);
        }

        _modelScale = s;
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

        // Friends' names, and a bot's while someone aims at her: their looks tell the fairies apart
        _tag = WorldLabels.Tag(22);
        _tag.Position = new Vector3(0, height + 0.45f, 0);
        // The outline carries the fairy's color, so tags tell the fairies apart at a glance
        _tag.OutlineModulate = new Color(_stats.Color.Darkened(0.65f), 0.9f);
        _tag.VisibilityRangeEnd = 0f; // friends can be found at any distance
        AddChild(_tag);

        Emote = new BotEmote { Position = _tag.Position };
        AddChild(Emote);

        _voiceIcon = WorldLabels.Icon(GameArt.Mic);
        _voiceIcon.Position = _tag.Position;
        AddChild(_voiceIcon);
    }

    public override void _PhysicsProcess(double delta)
    {
        // Remote fairies are moved only by incoming sync data
        if (Role == ControlRole.Remote) return;

        float dt = (float)delta;
        bool local = Role == ControlRole.LocalPlayer;
        bool carrying = Carrying != null;

        _magic.Step(this, local, dt);

        // Clinging, hanging, held or thrown: those replace the normal movement
        if (_special.TakeOver(this, local, dt))
        {
            RespawnIfFallen();
            return;
        }

        // Movement: players move relative to the camera. A waiting bot gets no input, so she stays
        // where she was left (e.g. on a plate); a following bot steers toward her leader.
        Vector3 dir;
        bool jumpHeld, jumpPressed;
        if (local)
        {
            dir = Steering();
            jumpHeld = Controls?.Held(GameAction.Jump) ?? false;
            jumpPressed = Controls?.Consume(GameAction.Jump) ?? false;
        }
        else
        {
            dir = _follower.Drive(this, Intent, Navigation, dt, out jumpPressed, out jumpHeld);
        }

        // Swift stands still while she holds a plant; the frog cannot leap with its tongue stuck
        bool tongue = MagicActive && Fairy == FairyType.Small && Riding >= 0;
        if (tongue) dir = local ? FairyMagic.OnTongue(this, dir) : Vector3.Zero;
        else if (MagicActive && Fairy == FairyType.Swift) dir = Vector3.Zero;
        if (tongue || MagicActive && Fairy == FairyType.Swift) jumpHeld = jumpPressed = false;

        // On an animal the animal moves her: faster, a great leap, no flying
        var stats = _stats;
        if (Riding >= 0)
        {
            stats = _stats with { Speed = RideSpeed, JumpVelocity = RideJumpVelocity };
            jumpHeld = false;
        }

        float speed = stats.Speed * (carrying ? CarrySpeedFactor : 1f);
        var vel = Velocity;
        vel.X = dir.X * speed;
        vel.Z = dir.Z * speed;
        vel.Y = _flight.Step(stats, Footing.Firm(this), GlobalPosition.Y, vel.Y, jumpHeld, jumpPressed,
            canJump: !carrying && Holding == null, canRecharge: !MagicActive, ref _energy, dt, variableJump: local && Riding < 0); // a frog always leaps in full
        Velocity = vel;
        MoveAndSlide();

        if (dir != Vector3.Zero)
        {
            // Pulling, the frog walks backward: its face stays toward what it holds
            var face = tongue ? MagicAim - GlobalPosition : dir;
            float target = Mathf.Atan2(-face.X, -face.Z);
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, target, 12f * dt), 0);
        }

        if (!local && Intent.Goal == null) _follower.Unstick(this, FollowTarget, dir, dt);

        RespawnIfFallen();
    }

    /// <summary>Where her player steers, relative to the camera.</summary>
    public Vector3 Steering()
    {
        var input = Controls?.Move() ?? Vector2.Zero;
        return new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, Rig?.Yaw ?? 0f);
    }

    /// <summary>Falling out of the world: only this fairy respawns.</summary>
    private void RespawnIfFallen()
    {
        if (GlobalPosition.Y < Level.ActiveFallLimit) Respawn();
    }

    /// <summary>Back to the group's last checkpoint. Call only where this fairy is simulated.</summary>
    public void Respawn()
    {
        Riding = -1;
        GlobalPosition = RespawnPoint + new Vector3(((int)Fairy - 1.5f) * 1.5f, 0.5f, 0);
        Velocity = Vector3.Zero;
        Launched = false;
    }

    /// <summary>Deforms the model around her feet (squash and stretch); one means no change.</summary>
    public void SetSquash(Vector3 factor)
    {
        if (_model != null) _model.Scale = factor * _modelScale;
    }

    public override void _Process(double delta)
    {
        // Animate from observed motion, so remote fairies animate too
        float dt = Mathf.Max((float)delta, 0.0001f);
        var motion = (GlobalPosition - _lastPosition) / dt;
        _lastPosition = GlobalPosition;
        bool airborne = Mathf.Abs(motion.Y) > 0.4f || (Role != ControlRole.Remote && !IsOnFloor());
        _model?.Animate(dt, airborne, new Vector2(motion.X, motion.Z).Length());

        // Names are for friends playing elsewhere: whoever plays at this screen needs none
        _tag.Visible = IsBot ? _highlighted : Role != ControlRole.LocalPlayer;
        _voiceIcon.Visible = Time.GetTicksMsec() < _talkingUntil;

        if (_saddle != null && _saddle.Disabled == Riding >= 0)
        {
            _saddle.Disabled = Riding < 0;
            _model.Position = new Vector3(0, Riding >= 0 ? SaddleHeight : 0, 0);
        }

        if (_perch != null && _perch.Disabled == Clinging) _perch.Disabled = !Clinging;

        // Lantern shines brighter while her magic is on (visible on every peer)
        if (_light != null)
        {
            float range = MagicActive ? MagicSystem.LanternRevealRadius : 6f;
            _light.OmniRange = Mathf.MoveToward(_light.OmniRange, range, 20f * (float)delta);
            _light.LightEnergy = MagicActive ? 4f : 2f;
        }
    }
}
