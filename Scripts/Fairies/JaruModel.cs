using CoopWalk.Core;
using CoopWalk.Magic;
using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Jaru (Heavy) in the cel-shaded style: a rigged model (tools/art/make_jaru.py) whose bones are
/// posed here every frame, so states blend freely: idle, walk, flight, lifting a stone, holding
/// Small over her head, hanging, clinging, a charged wind-up and the two throws.
/// </summary>
public partial class JaruModel : ToonFairyModel
{
    private const float ThrowTime = 0.55f;
    protected override string ModelPath => "res://Assets/Models/jaru.glb";
    protected override float ModelScale => 0.9f; // the model is about 2 m with her flower; fairies are about 1.8

    private float _time, _walkTime, _flapTime;
    private float _walk, _air, _lift, _holdSmall, _hang, _cling, _windup;
    private float _rockThrow = 9f, _smallThrow = 9f; // seconds since each throw
    private HeavyObject _lastCarry;
    private bool _wasHoldingSmall;
    private JaruSpines _spines;

    public override void _Ready()
    {
        base._Ready();
        _spines = new JaruSpines(Skeleton);
    }

    /// <summary>What Jaru is doing this frame; everything her pose depends on.</summary>
    public readonly record struct State(bool Airborne, float Speed, bool Lifting, bool HoldingSmall,
        bool Hanging, bool Clinging, float Charge);

    /// <summary>Called every frame with what the fairy is doing, as observed from her motion.</summary>
    public override void Animate(float dt, bool airborne, float speed)
    {
        if (Me == null) return;
        var small = Roster?[FairyType.Small];
        bool holdingSmall = small != null && small.HeldBy == Me;
        var carry = Me.Carrying;
        // Throws are seen on every peer as the thing leaving her hands in flight
        if (_lastCarry != null && carry == null && _lastCarry.Thrown) StartThrow(false);
        if (_wasHoldingSmall && !holdingSmall && small is { Launched: true }) StartThrow(true);
        _lastCarry = carry;
        _wasHoldingSmall = holdingSmall;
        float charge = Me.Role == ControlRole.LocalPlayer ? Roster?.Game?.Strength?.Charge ?? 0 : 0;
        Pose(dt, new State(airborne && !Me.Hanging && !Me.Clinging, speed, carry != null, holdingSmall,
            Me.Hanging, Me.Clinging, charge));
    }

    /// <summary>Starts the throw swing: of Small (one arm) or of a stone (both arms).</summary>
    public void StartThrow(bool small)
    {
        if (small) _smallThrow = 0;
        else _rockThrow = 0;
    }

    public override void Idle(float dt) => Pose(dt, default);

    /// <summary>Poses the skeleton for this frame's state, easing from the previous one.</summary>
    public void Pose(float dt, State s)
    {
        if (Skeleton == null) return;
        _time += dt;
        _spines.Step(Roster?.Game?.Levels?.SpinesGrown ?? true, dt);
        BeginPose();
        _rockThrow += dt;
        _smallThrow += dt;
        Ease(ref _air, s.Airborne ? 1 : 0, 6, dt);
        Ease(ref _walk, s.Airborne ? 0 : Mathf.Clamp(s.Speed / 5f, 0, 1), 5, dt);
        Ease(ref _lift, s.Lifting ? 1 : 0, 6, dt);
        Ease(ref _holdSmall, s.HoldingSmall ? 1 : 0, 6, dt);
        Ease(ref _hang, s.Hanging ? 1 : 0, 8, dt);
        Ease(ref _cling, s.Clinging ? 1 : 0, 8, dt);
        Ease(ref _windup, s.Charge, 10, dt);
        _walkTime += dt * (3.5f + s.Speed * 1.5f);
        _flapTime += dt * Mathf.Lerp(4f, 26f, _air);

        float step = Mathf.Sin(_walkTime);
        float breathe = Mathf.Sin(_time * 1.8f);

        // Arms: forward (around X: down -> front -> up), out (away from the body), elbow bend
        float swing = 0.55f * step * _walk;
        var armR = new ArmPose(-swing, 0.06f + 0.03f * breathe, 0.1f);
        var armL = new ArmPose(swing, 0.06f + 0.03f * breathe, 0.1f);
        armR = armR.Lerp(new ArmPose(0.3f, 0.95f, 0.2f), _air);
        armL = armL.Lerp(new ArmPose(0.3f, 0.95f, 0.2f), _air);
        // Lifting a stone: both arms reach forward under it, a little wobble from the strain
        float strain = 0.04f * Mathf.Sin(_time * 21f) * _lift;
        armR = armR.Lerp(new ArmPose(0.95f + strain, -0.25f, 0.5f), _lift);
        armL = armL.Lerp(new ArmPose(0.95f - strain, -0.25f, 0.5f), _lift);
        // Holding Small on her head: the right hand steadies her from above
        armR = armR.Lerp(new ArmPose(2.75f, -0.35f, 1.0f), _holdSmall);
        // Charged wind-up: the stone goes up over her head, or Small is pulled back
        armR = armR.Lerp(new ArmPose(2.9f, 0.05f, 0.5f), _windup * Mathf.Max(_lift, _holdSmall));
        armL = armL.Lerp(new ArmPose(2.9f, 0.05f, 0.5f), _windup * _lift);
        // Hanging on a rope: both arms straight up; clinging: arms forward against the wall
        armR = armR.Lerp(new ArmPose(3.0f, -0.1f, 0.1f), _hang).Lerp(new ArmPose(1.5f, 0.35f, 0.3f), _cling);
        armL = armL.Lerp(new ArmPose(3.0f, -0.1f, 0.1f), _hang).Lerp(new ArmPose(1.5f, 0.35f, 0.3f), _cling);
        // Throws: a fast swing from over the head to the front, then back to the pose underneath
        float rock = Throw(_rockThrow), toss = Throw(_smallThrow);
        if (rock > 0)
        {
            var swingPose = new ArmPose(Mathf.Lerp(2.9f, 0.7f, Swing(_rockThrow)), 0f, 0.2f);
            armR = armR.Lerp(swingPose, rock);
            armL = armL.Lerp(swingPose, rock);
        }
        if (toss > 0) armR = armR.Lerp(new ArmPose(Mathf.Lerp(3.0f, 0.5f, Swing(_smallThrow)), 0.15f, 0.3f), toss);
        PoseArm("R", 1, armR);
        PoseArm("L", -1, armL);

        // Body: bob and waddle while walking, lean into the walk, lean back under a load,
        // lunge forward with a throw
        float lean = -0.08f * _walk + 0.12f * _lift - 0.15f * _air + 0.18f * _windup
            - 0.35f * Mathf.Max(rock, toss * 0.6f) * Mathf.Sin(Mathf.Pi * Swing(Mathf.Max(0, Mathf.Min(_rockThrow, _smallThrow))));
        float waddle = 0.09f * step * _walk;
        Turn("Body", new Quaternion(Vector3.Right, lean) * new Quaternion(Vector3.Back, waddle));
        Shift("Body", new Vector3(0, Mathf.Abs(step) * 0.05f * _walk + 0.012f * breathe * (1 - _walk) - 0.04f * _lift, 0));
        Turn("Head", new Quaternion(Vector3.Back, -waddle * 0.6f) * new Quaternion(Vector3.Right, 0.03f * breathe - lean * 0.3f));

        // Feet: step forward and up in turn; dangle in the air
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "R" : "L";
            float phase = i == 0 ? step : -step;
            float lift = Mathf.Max(0, Mathf.Cos(_walkTime + (i == 0 ? 0 : Mathf.Pi))) * 0.1f * _walk;
            Shift($"Foot_{side}", new Vector3(0, lift + 0.06f * _air, -0.17f * phase * _walk));
            Turn($"Foot_{side}", new Quaternion(Vector3.Right, -0.35f * phase * _walk + 0.45f * _air));
        }

        // Wings: a lazy flutter on the ground, a fast beat in the air
        float flap = Mathf.Sin(_flapTime) * Mathf.Lerp(0.12f, 0.7f, _air);
        Turn("Wing_R", new Quaternion(Vector3.Up, 0.25f - flap));
        Turn("Wing_L", new Quaternion(Vector3.Up, -0.25f + flap));

        Apply();
    }

    /// <summary>Weight of a throw over time: on at once, fading out by the end.</summary>
    private static float Throw(float t) => t >= ThrowTime ? 0 : 1 - Mathf.SmoothStep(0.5f * ThrowTime, ThrowTime, t);

    /// <summary>Progress of the arm swing: quick at first, done by 40% of the throw.</summary>
    private static float Swing(float t) => Mathf.Clamp(t / (0.4f * ThrowTime), 0, 1);
}
