using Godot;

namespace CoopWalk.Camera;

/// <summary>
/// A local player's camera and HUD. There is one rig per player at this machine; it follows whichever
/// fairy they currently control, so swapping fairies just changes the target.
/// It also finds the bot fairy under the crosshair, which is the swap target.
/// </summary>
public partial class CameraRig : Node3D
{
    // Base speeds; the player's multipliers are in GameSettings
    private const float MouseSpeed = 0.003f; // radians per pixel
    private const float StickSpeed = 3f;     // radians per second
    private const float MinPitch = -1.2f;
    private const float MaxPitch = 0.5f;
    private const float SwapRange = 40f;
    // The camera frames from above the fairy, so the screen centre is clear of her head
    private const float FramingHeight = 1.3f;
    private const float Distance = 6f;
    private const float TooClose = 1.05f; // to her head, for her size: she would fill the picture

    private const float ShakeSeconds = 0.3f;
    private const float KickReturnPerSecond = 40f; // degrees of field of view

    private const uint AllLayers = 0xFFFFF;

    private float _shake, _kick, _baseFov;

    /// <summary>The camera's shake now, in metres (zero at rest).</summary>
    public float ShakeNow => _shake;

    /// <summary>The field of view added now, in degrees (zero at rest).</summary>
    public float FovKickNow => _kick;

    /// <summary>A short jolt, fading in a third of a second.</summary>
    public void Shake(float metres)
    {
        if (GameSettings.CameraEffects) _shake = Mathf.Max(_shake, metres);
    }

    /// <summary>Widens the view by <paramref name="degrees"/>, which then eases back (a sense of speed).</summary>
    public void Kick(float degrees)
    {
        if (GameSettings.CameraEffects) _kick = Mathf.Max(_kick, degrees);
    }

    public float Yaw { get; private set; }
    public float Pitch => _pitch;

    /// <summary>Turns the view by a mouse or stick movement (x right, y down, in radians).</summary>
    public void Turn(Vector2 movement)
    {
        var look = GameSettings.Look(movement);
        SetLook(Yaw - look.X, _pitch - look.Y);
    }

    public void SetLook(float yaw, float pitch)
    {
        Yaw = yaw;
        _pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
    }

    /// <summary>Where the camera is looking. Throws follow it.</summary>
    public Vector3 LookDirection => -_camera.GlobalBasis.Z;
    public Vector3 Eye => _camera.GetCameraTransform().Origin;

    /// <summary>Every local camera rig is in this group (levels give each camera the look of the area it is in).</summary>
    public const string Group = "camera_rigs";

    /// <summary>The rig's camera, e.g. for an area's own environment (null = the world's).</summary>
    public Camera3D Camera => _camera;

    /// <summary>The player is aiming something, so the crosshair shows at full strength.</summary>
    public bool Aiming { get; set; }
    public FairyCharacter Target { get; private set; }
    public FairyCharacter Highlighted { get; private set; }

    /// <summary>World point under the crosshair (or the far end of the ray). Used to aim magic.</summary>
    public Vector3 AimPoint { get; private set; }

    /// <summary>Context help shown at the bottom when no swap target is highlighted. Set by Main.</summary>
    public string ContextHint { get; set; } = "";

    /// <summary>This player's id, to word the bot order hint. Set by the roster.</summary>
    public long PlayerId { get; set; }

    /// <summary>This view's player controls (camera stick, and whether the mouse turns this camera).</summary>
    public PlayerInput Controls { get; set; }

    /// <summary>Split-screen: which player and device this view belongs to, shown in the corner.</summary>
    public string PlayerLabel { get; set; } = "";

    /// <summary>Split-screen: what to tell this player about their device (empty: nothing).</summary>
    public string DeviceNotice { get; set; } = "";

    /// <summary>How to join with a gamepad just plugged in (empty: no offer). Set by CouchPlayers.</summary>
    public string JoinOffer { get; set; } = "";

    /// <summary>The microphone icon on this view: the first player's, and only online.</summary>
    public MicState Mic { get; set; }

    /// <summary>The player took this fairy a moment ago.</summary>
    public bool JustSwapped => _sinceSwap < TipSeconds;

    private const double TipSeconds = 5;
    private double _sinceSwap;

    private AudioListener3D _listener;
    private FairyCharacter _shownFairy;

    private float _pitch = -0.35f;
    private readonly CameraBoom _boom = new();
    private Camera3D _camera;
    private PlayerHud _hud;

    public override void _Ready()
    {
        // Overview position until the player controls a fairy
        Position = new Vector3(0, 2, 8);

        AddToGroup(Group);
        _camera = new Camera3D { Current = true };
        AddChild(_camera);
        _baseFov = _camera.Fov;

        // We hear the world from the fairy's head, not from the camera behind her,
        // so proximity voice depends on where the fairies actually stand.
        _listener = new AudioListener3D();
        AddChild(_listener);
        _listener.MakeCurrent();

        BuildHud();
    }

    private void BuildHud()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        _hud = new PlayerHud { Visible = false };
        layer.AddChild(_hud);
    }

    /// <summary>Looks and listens in the viewport it was just moved to.</summary>
    public void TakeView()
    {
        _camera.MakeCurrent();
        _listener.MakeCurrent();
    }

    /// <summary>Follow a new fairy (or none). The camera keeps its angle so the swap feels continuous.</summary>
    public void SetTarget(FairyCharacter target)
    {
        if (Target == target) return;
        Target = target;
        _sinceSwap = 0;
        _boom.Ignore(target);
        _hud.Visible = target != null;
        if (target == null) SetHighlighted(null);
    }

    /// <summary>Turns the view if this player uses the mouse. Called by LocalPlayers.</summary>
    public void MouseLook(Vector2 pixels)
    {
        if (Target == null || !(Controls?.UsesMouse ?? true)) return;
        Turn(pixels * MouseSpeed * GameSettings.MouseSensitivity);
    }

    public override void _Process(double delta)
    {
        if (Target != null)
        {
            // Right stick orbits the camera (mouse look arrives through MouseLook)
            float dt = (float)delta;
            _sinceSwap += delta;
            var look = Controls?.Look() ?? Vector2.Zero;
            Turn(look * StickSpeed * GameSettings.StickSensitivity * dt);

            GlobalPosition = Target.GlobalPosition + new Vector3(0, 1.4f * Target.Stats.Scale, 0);
            _shake = Mathf.MoveToward(_shake, 0f, _shake * (float)delta / ShakeSeconds * 3f + 0.0005f);
            _kick = Mathf.MoveToward(_kick, 0f, KickReturnPerSecond * (float)delta);
            _camera.Fov = _baseFov + _kick;
            _camera.HOffset = (float)GD.RandRange(-1.0, 1.0) * _shake;
            _camera.VOffset = (float)GD.RandRange(-1.0, 1.0) * _shake;
            // Listener faces where the camera looks, so left/right voices pan correctly
            _listener.GlobalRotation = new Vector3(0, Yaw, 0);
            UpdateHud();
        }
        PlaceCamera();
    }

    /// <summary>Behind and above the fairy, or as near to that as walls and ceilings allow.</summary>
    private void PlaceCamera()
    {
        var look = Basis.FromEuler(new Vector3(_pitch, Yaw, 0));
        var up = look.Y * (Target == null ? 0 : FramingHeight * Target.Stats.Scale);
        var at = _boom.Place(GetWorld3D().DirectSpaceState, GlobalPosition, up, look.Z * Distance);
        _camera.GlobalTransform = new Transform3D(look, at);
        HideTarget(Target != null && at.DistanceTo(GlobalPosition) < TooClose * Target.Stats.Scale);
    }

    /// <summary>With no room at all, this view (and no other) leaves out the fairy it looks past.</summary>
    private void HideTarget(bool hide)
    {
        if (hide)
        {
            // A layer of her own, which every other camera shows
            uint layer = 1u << (16 + (int)Target.Fairy);
            if (_camera.CullMask == (AllLayers & ~layer)) return;
            foreach (var node in Target.FindChildren("*", nameof(VisualInstance3D), true, false))
                if (node is GeometryInstance3D part) part.Layers = layer;
            _camera.CullMask = AllLayers & ~layer;
        }
        else if (_camera.CullMask != AllLayers) _camera.CullMask = AllLayers;
    }

    private void UpdateHud()
    {
        if (_shownFairy != Target || _shownFairy.Fairy != Target.Fairy)
        {
            _shownFairy = Target;
            _hud.SetFairy(Target.Fairy, Target.Stats);
        }
        _hud.SetEnergy(Target.Energy, Target.Stats.MaxEnergy);
        _hud.SetNotice(string.IsNullOrEmpty(DeviceNotice) ? JoinOffer : DeviceNotice);
        Bindings.HintsForPad = Controls?.OnGamepad ?? false;
        _hud.SetCorner(PlayerLabel, Mic);

        // Bot hint wins; otherwise show what the player can do here
        _hud.SetHint(Highlighted != null
            ? Loc.T("{0}: swap to {1}   |   {2}: {3}   |   {4}: help here", Bindings.Hint(InputSetup.Swap), Highlighted.Stats.DisplayName, Bindings.Hint(InputSetup.BotToggle), Highlighted.FollowPlayer == PlayerId ? "wait here" : "follow me", Bindings.Hint(InputSetup.Help))
            : ContextHint, Highlighted != null, stays: Target.Riding >= 0 && Target.MagicActive);
        _hud.SetAiming(Aiming || Target.MagicActive || Highlighted != null);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Target == null) return;

        // Ray from the center of the screen: the first bot fairy hit is the swap target
        var from = _camera.GetCameraTransform().Origin; // includes the framing offset
        var to = from - _camera.GlobalBasis.Z * SwapRange;
        // Freed at once: this runs every frame, and thousands left for the garbage collector can abort the exit
        using var query = PhysicsRayQueryParameters3D.Create(from, to);
        query.Exclude = new Godot.Collections.Array<Rid> { Target.GetRid() };
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);

        AimPoint = hit.Count > 0 ? hit["position"].AsVector3() : to;

        FairyCharacter found = null;
        if (hit.Count > 0 && hit["collider"].AsGodotObject() is FairyCharacter p && p.IsBot) found = p;
        SetHighlighted(found);
    }

    private void SetHighlighted(FairyCharacter fairy)
    {
        if (Highlighted == fairy) return;
        Highlighted?.SetHighlighted(false);
        Highlighted = fairy;
        fairy?.SetHighlighted(true);
    }
}
