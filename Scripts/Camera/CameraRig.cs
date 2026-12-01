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

    public float Yaw { get; private set; }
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

    private AudioListener3D _listener;
    private Label _micLabel;

    private float _pitch = -0.35f;
    private SpringArm3D _arm;
    private Camera3D _camera;
    private Control _hud;
    private ProgressBar _energyBar;
    private Label _fairyLabel;
    private Label _swapHint;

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
        _hud = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _hud.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _hud.Visible = false;
        layer.AddChild(_hud);

        var crosshair = new Label { Text = "+", HorizontalAlignment = HorizontalAlignment.Center };
        crosshair.SetAnchorsPreset(Control.LayoutPreset.Center);
        crosshair.OffsetLeft = -10; crosshair.OffsetRight = 10;
        crosshair.OffsetTop = -12; crosshair.OffsetBottom = 12;
        _hud.AddChild(crosshair);

        _swapHint = new Label { HorizontalAlignment = HorizontalAlignment.Center, Visible = false };
        _swapHint.SetAnchorsPreset(Control.LayoutPreset.Center);
        _swapHint.OffsetLeft = -200; _swapHint.OffsetRight = 200;
        _swapHint.OffsetTop = 16; _swapHint.OffsetBottom = 40;
        _swapHint.Modulate = Colors.Yellow;
        _hud.AddChild(_swapHint);

        _fairyLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _fairyLabel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _fairyLabel.OffsetLeft = -200; _fairyLabel.OffsetRight = 200;
        _fairyLabel.OffsetTop = -66; _fairyLabel.OffsetBottom = -44;
        _hud.AddChild(_fairyLabel);

        _micLabel = new Label();
        _micLabel.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _micLabel.OffsetLeft = 12; _micLabel.OffsetRight = 500;
        _micLabel.OffsetTop = -36; _micLabel.OffsetBottom = -12;
        _hud.AddChild(_micLabel);

        _energyBar = new ProgressBar { ShowPercentage = false };
        _energyBar.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _energyBar.OffsetLeft = -110; _energyBar.OffsetRight = 110;
        _energyBar.OffsetTop = -40; _energyBar.OffsetBottom = -24;
        _hud.AddChild(_energyBar);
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
            // Listener faces where the camera looks, so left/right voices pan correctly
            _listener.GlobalRotation = new Vector3(0, Yaw, 0);
            _micLabel.Text = string.IsNullOrEmpty(PlayerLabel) ? MicStatus : PlayerLabel;
            _energyBar.MaxValue = Target.Stats.MaxEnergy;
            _energyBar.Value = Target.Energy;
            // Split-screen views are narrow: keep the line short there
            _fairyLabel.Text = string.IsNullOrEmpty(PlayerLabel)
                ? $"You are {Target.Stats.DisplayName} ({Target.Stats.Flower})   |   Q / LB: next free fairy   |   Z / V: all bots follow / wait"
                : $"You are {Target.Stats.DisplayName} ({Target.Stats.Flower})";

            // Bot hint wins; otherwise show what the player can do here
            _swapHint.Text = Highlighted != null
                ? $"E / Y: swap to {Highlighted.Stats.DisplayName}   |   C / B: {(Highlighted.FollowPeer == LocalPeer ? "wait here" : "follow me")}"
                : ContextHint;
            _swapHint.Visible = !string.IsNullOrEmpty(_swapHint.Text);
        }
        _arm.Rotation = new Vector3(_pitch, Yaw, 0);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Target == null) return;

        // Ray from the center of the screen: the first bot fairy hit is the swap target
        var from = _camera.GlobalPosition;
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
