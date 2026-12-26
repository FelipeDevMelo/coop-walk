using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Ipe (Swift) in the cel-shaded style: a little ipe-amarelo in bloom (tools/art/make_ipe.py) built to
/// read as the fastest fairy: a crown swept back like a comet, two quills of flowers trailing behind,
/// springy legs on tiptoe and long pointed seed wings. Posed in code: idle (a sprinter waiting for the
/// start, tapping a foot), a leaning run with whirling legs, flight, the air dash (a quick crouch, then
/// flat out, quills and wings whipping back) and growing a plant. Golden petals trail behind her when she
/// runs fast and burst out when she dashes.
/// </summary>
public partial class IpeModel : ToonFairyModel
{
    protected override string ModelPath => "res://Assets/Models/ipe.glb";
    protected override float ModelScale => 1.25f; // the model is about 1.45 tall; fairies are about 1.8

    /// <summary>Horizontal speed above which an airborne Ipe is dashing (a dash is 22, her run 9).</summary>
    private const float DashSpeed = 14f;
    /// <summary>Ground speed above which petals trail behind her.</summary>
    private const float TrailSpeed = 6.5f;

    private float _time, _walkTime, _flapTime;
    private float _walk, _air, _dash, _grow;
    private float _trail;          // how far the quills stream back, eased behind her speed
    private float _whip;           // the quill tips lag the roots: eased after _trail
    private float _sinceDash = 9f; // seconds since the dash started, for the crouch before it
    private bool _wasDashing;

    private CpuParticles3D _petals, _burst;

    /// <summary>What Ipe is doing this frame; everything her pose depends on.</summary>
    public readonly record struct State(bool Airborne, float Speed, bool Dashing, bool Growing);

    public override void _Ready()
    {
        base._Ready();
        _petals = Petals(36, 0.9f, false);
        _burst = Petals(28, 0.7f, true);
    }

    /// <summary>Golden petals in world space, so they stay behind as she runs on.</summary>
    private CpuParticles3D Petals(int amount, float lifetime, bool burst)
    {
        var fade = new Gradient();
        fade.SetColor(0, new Color("ffd23a"));
        fade.SetColor(1, new Color(1f, 0.62f, 0.1f, 0f));
        var p = new CpuParticles3D
        {
            Amount = amount, Lifetime = lifetime, Emitting = false, LocalCoords = false,
            OneShot = burst, Explosiveness = burst ? 0.95f : 0f,
            Mesh = new QuadMesh { Size = new Vector2(0.11f, 0.07f) },
            Position = new Vector3(0, 1.1f, 0.25f),
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.35f,
            Direction = new Vector3(0, 0.6f, 1), Spread = burst ? 70 : 30,
            InitialVelocityMin = burst ? 2.5f : 0.5f, InitialVelocityMax = burst ? 4.5f : 1.4f,
            Gravity = new Vector3(0, -1.5f, 0), DampingMin = 1, DampingMax = 2.5f,
            AngleMin = 0, AngleMax = 360, AngularVelocityMin = -240, AngularVelocityMax = 240,
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.3f, Color = new Color("ffd23a"), ColorRamp = fade,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        p.MaterialOverride = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        };
        AddChild(p);
        return p;
    }

    public override void Animate(float dt, bool airborne, float speed)
    {
        if (Me == null) return;
        // The dash is seen on every peer from her speed, so it needs no replicated flag
        Pose(dt, new State(airborne, speed, airborne && speed > DashSpeed, Me.MagicActive));
    }

    public override void Idle(float dt) => Pose(dt, default);

    /// <summary>Poses the skeleton for this frame's state, easing from the previous one.</summary>
    public void Pose(float dt, State s)
    {
        if (Skeleton == null) return;
        _time += dt;
        _sinceDash += dt;
        if (s.Dashing && !_wasDashing)
        {
            _sinceDash = 0;
            _burst?.Restart();
        }
        _wasDashing = s.Dashing;
        if (_petals != null) _petals.Emitting = s.Dashing || !s.Airborne && s.Speed > TrailSpeed;

        BeginPose();
        Ease(ref _dash, s.Dashing ? 1 : 0, 12, dt);
        Ease(ref _air, s.Airborne && !s.Dashing ? 1 : 0, 7, dt);
        Ease(ref _walk, s.Airborne ? 0 : Mathf.Clamp(s.Speed / 9f, 0, 1), 6, dt);
        Ease(ref _grow, s.Growing ? 1 : 0, 5, dt);
        Ease(ref _trail, Mathf.Clamp(s.Speed / 9f, 0, 1.4f), 4, dt);
        Ease(ref _whip, _trail, 2.5f, dt);
        _walkTime += dt * (7f + s.Speed * 1.7f);                  // short legs going like wheels
        _flapTime += dt * Mathf.Lerp(6f, 32f, Mathf.Max(_air, _dash * 0.5f));

        float step = Mathf.Sin(_walkTime);
        float breathe = Mathf.Sin(_time * 2.4f);
        float pulse = Mathf.Sin(_time * 6f);                        // the rhythm of her growing magic
        float still = (1 - _walk) * (1 - _air) * (1 - _dash) * (1 - _grow);
        // a quick crouch before the dash, then the stretch
        float crouch = _sinceDash < 0.1f ? Mathf.Sin(_sinceDash / 0.1f * Mathf.Pi) : 0;
        float tap = Mathf.Max(0, Mathf.Sin(_time * 7f)) * Mathf.Max(0, Mathf.Sin(_time * 0.9f)); // an impatient foot

        // Arms: a sprinter's ready stance, pumping hard when she runs, out in flight, swept back in a
        // dash, raised to the plant while she grows it
        var ready = new ArmPose(-0.25f, 0.3f + 0.03f * breathe, 0.9f);
        var armR = ready with { Forward = ready.Forward * still - 1.2f * step * _walk, Elbow = Mathf.Lerp(ready.Elbow, 1.4f, _walk) };
        var armL = ready with { Forward = ready.Forward * still + 1.2f * step * _walk, Elbow = Mathf.Lerp(ready.Elbow, 1.4f, _walk) };
        var spread = new ArmPose(0.2f, 1.25f, 0.3f);
        var swept = new ArmPose(-1.2f, 0.3f, 0.05f);
        var reach = new ArmPose(2.2f + 0.06f * pulse, 0.35f, 0.25f);
        armR = armR.Lerp(spread, _air).Lerp(swept, _dash).Lerp(reach, _grow);
        armL = armL.Lerp(spread, _air).Lerp(swept, _dash).Lerp(reach, _grow);
        PoseArm("R", 1, armR);
        PoseArm("L", -1, armL);

        // Body: leaning forward even at rest, hard into the run, flat out in a dash
        float lean = -0.15f * still - 0.35f * _walk - 0.1f * _air - 1.1f * _dash + 0.08f * _grow + 0.35f * crouch;
        float waddle = 0.06f * step * _walk + 0.08f * Mathf.Sin(_time * 3f) * _grow;
        Turn("Body", new Quaternion(Vector3.Right, lean) * new Quaternion(Vector3.Back, waddle));
        float bounce = Mathf.Abs(step) * 0.06f * _walk + 0.012f * Mathf.Abs(breathe) * still - 0.08f * crouch;
        Shift("Body", new Vector3(0, bounce, 0));
        // the face keeps looking ahead
        float nod = 0.02f * breathe - 0.6f * lean + 0.04f * Mathf.Abs(step) * _walk - 0.15f * _grow;
        Turn("Head", new Quaternion(Vector3.Right, nod) * new Quaternion(Vector3.Back, -waddle * 0.7f));

        // Legs: on tiptoe with one foot back at rest (tapping), whirling in the run, tucked in flight,
        // trailing straight in a dash, planted while she channels
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "R" : "L";
            float phase = i == 0 ? step : -step;
            float lift = Mathf.Max(0, Mathf.Cos(_walkTime + (i == 0 ? 0 : Mathf.Pi)));
            float stance = i == 0 ? 0.25f : -0.35f;                 // right foot forward, left back
            float leg = stance * still + 1.1f * phase * _walk + (i == 0 ? 0.7f : 0.2f) * _air - 0.25f * _dash
                        + 0.6f * crouch + (i == 0 ? 0.15f : -0.15f) * _grow;
            float knee = (i == 0 ? -0.2f : -0.5f - 0.4f * tap) * still - 1.6f * lift * _walk
                         - (i == 0 ? 1.3f : 0.6f) * _air - 0.2f * _dash - 1.0f * crouch;
            Turn($"Leg_{side}", new Quaternion(Vector3.Right, leg));
            Turn($"Foot_{side}", new Quaternion(Vector3.Right, knee));
        }

        // Quills: bob at rest, stream back with speed (the tips lag behind and whip), flat out in a dash
        // the head already counters the body's lean, so they only lift a little with speed
        float back = -0.12f * _trail - 0.1f * _dash - 0.15f * _grow;
        float sway = 0.06f * Mathf.Sin(_time * 2.2f) + 0.12f * step * _walk + 0.12f * pulse * _grow;
        float whip = 0.4f * (_trail - _whip) + 0.25f * _dash + 0.1f * Mathf.Sin(_time * 9f) * (_walk + _dash);
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "R" : "L";
            float sign = i == 0 ? 1 : -1;
            Turn($"Tuft_{side}", new Quaternion(Vector3.Right, back + sway) * new Quaternion(Vector3.Up, sign * 0.15f * _dash));
            Turn($"TuftTip_{side}", new Quaternion(Vector3.Right, whip + 0.5f * sway));
        }

        // Seed wings: folded back at rest, a fast beat in flight, pressed flat in a dash
        float flap = Mathf.Sin(_flapTime) * Mathf.Lerp(0.1f, 0.75f, _air);
        float fold = 0.15f * still - 0.8f * _dash;
        Turn("Wing_R", new Quaternion(Vector3.Up, fold - flap));
        Turn("Wing_L", new Quaternion(Vector3.Up, -fold + flap));

        Apply();
    }
}
