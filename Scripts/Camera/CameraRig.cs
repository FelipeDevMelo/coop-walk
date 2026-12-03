using Godot;

namespace CoopWalk.Camera;

/// <summary>
/// The local player's camera and HUD. There is one rig per game instance; it follows whichever
/// fairy this player currently controls, so swapping fairies just changes the target.
/// It also finds the bot fairy under the crosshair, which is the swap target.
/// </summary>
public partial class CameraRig : Node3D
{
    private const float MouseSensitivity = 0.003f;
    private const float StickSensitivity = 3f;
    private const float MinPitch = -1.2f;
    private const float MaxPitch = 0.5f;
    private const float SwapRange = 40f;
    // The camera frames from above the fairy, so the screen centre is clear of her head
    private const float FramingHeight = 1.3f;

    public float Yaw { get; private set; }

    public void SetLook(float yaw, float pitch)
    {
        Yaw = yaw;
        _pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
    }

    /// <summary>Where the camera is looking. Throws follow it.</summary>
    public Vector3 LookDirection => -_camera.GlobalBasis.Z;
    public Vector3 Eye => _camera.GetCameraTransform().Origin;

    /// <summary>The player is aiming something, so the crosshair shows at full strength.</summary>
    public bool Aiming { get; set; }
    public FairyCharacter Target { get; private set; }
    public FairyCharacter Highlighted { get; private set; }

    /// <summary>World point under the crosshair (or the far end of the ray). Used to aim magic.</summary>
    public Vector3 AimPoint { get; private set; }

    /// <summary>Context help shown under the crosshair when no swap target is highlighted. Set by Main.</summary>
    public string ContextHint { get; set; } = "";

    /// <summary>This instance's peer id, to word the bot order hint. Set by Main.</summary>
    public long LocalPeer { get; set; }

    /// <summary>This view's player controls (camera stick, and whether the mouse turns this camera).</summary>
    public PlayerInput Controls { get; set; }

    /// <summary>Split-screen: which player and device this view belongs to, shown in the corner.</summary>
    public string PlayerLabel { get; set; } = "";

    /// <summary>Microphone status line for the HUD. Set by Main.</summary>
    public string MicStatus { get; set; } = "";

    /// <summary>Whether this player's voice is being sent right now (gold mic icon).</summary>
    public bool MicTalking { get; set; }

    private AudioListener3D _listener;
    private FairyCharacter _shownFairy;

    private float _pitch = -0.35f;
    private SpringArm3D _arm;
    private Camera3D _camera;
    private PlayerHud _hud;

    public override void _Ready()
    {
        // Overview position until the player controls a fairy
        Position = new Vector3(0, 2, 8);

        // The spring arm pulls the camera in when walls are behind the fairy
        _arm = new SpringArm3D { SpringLength = 6f, Margin = 0.3f };
        AddChild(_arm);
        _camera = new Camera3D { Current = true };
        _arm.AddChild(_camera);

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

    /// <summary>Follow a new fairy (or none). The camera keeps its angle so the swap feels continuous.</summary>
    public void SetTarget(FairyCharacter target)
    {
        if (Target == target) return;
        Target = target;
        _arm.ClearExcludedObjects();
        if (target != null) _arm.AddExcludedObject(target.GetRid());
        _hud.Visible = target != null;
        if (target == null) SetHighlighted(null);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Target == null) return;
        if (@event is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured &&
            (Controls?.UsesMouse ?? true))
        {
            Yaw -= motion.Relative.X * MouseSensitivity;
            _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * MouseSensitivity, MinPitch, MaxPitch);
        }
    }

    public override void _Process(double delta)
    {
        if (Target != null)
        {
            // Right stick orbits the camera (mouse look is handled in _UnhandledInput)
            float dt = (float)delta;
            var look = Controls?.Look() ?? Vector2.Zero;
            Yaw -= look.X * StickSensitivity * dt;
            _pitch = Mathf.Clamp(_pitch - look.Y * StickSensitivity * dt, MinPitch, MaxPitch);

            GlobalPosition = Target.GlobalPosition + new Vector3(0, 1.4f * Target.Stats.Scale, 0);
            _camera.VOffset = FramingHeight * Target.Stats.Scale;
            // Listener faces where the camera looks, so left/right voices pan correctly
            _listener.GlobalRotation = new Vector3(0, Yaw, 0);
            UpdateHud();
        }
        _arm.Rotation = new Vector3(_pitch, Yaw, 0);
    }

    private void UpdateHud()
    {
        if (_shownFairy != Target || _shownFairy.Fairy != Target.Fairy)
        {
            _shownFairy = Target;
            _hud.SetFairy(Target.Fairy, Target.Stats);
        }
        _hud.SetEnergy(Target.Energy, Target.Stats.MaxEnergy);
        bool split = !string.IsNullOrEmpty(PlayerLabel);
        // Split-screen views are narrow: no help line there, and the corner names the player
        _hud.SetHelp(split ? "" : "Q / LB: next free fairy   |   Z / V: all bots follow / wait");
        if (split) _hud.SetCorner(PlayerLabel, null);
        else _hud.SetCorner(MicStatus, MicStatus == "" ? null : MicTalking);

        // Bot hint wins; otherwise show what the player can do here
        _hud.SetHint(Highlighted != null
            ? $"E / Y: swap to {Highlighted.Stats.DisplayName}   |   C / B: {(Highlighted.FollowPeer == LocalPeer ? "wait here" : "follow me")}"
            : ContextHint, Highlighted != null);
        _hud.SetAiming(Aiming || Target.MagicActive || Highlighted != null);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Target == null) return;

        // Ray from the center of the screen: the first bot fairy hit is the swap target
        var from = _camera.GetCameraTransform().Origin; // includes the framing offset
        var to = from - _camera.GlobalBasis.Z * SwapRange;
        var query = PhysicsRayQueryParameters3D.Create(from, to);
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
