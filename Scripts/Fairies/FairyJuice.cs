using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// The feel around a fairy's jumps, on every peer: a puff of dust (tinted with her colour) when she leaves the
/// ground, lands or starts to fly, a squash and stretch of her model, a sound with her own timbre, and for the
/// player's own fairy a camera shake (Jaru's heavy landings). Nothing here moves her or changes what she can do.
/// It reads what is observable on every peer, the way her animations do: a remote fairy's jump is seen as motion.
/// </summary>
public partial class FairyJuice : Node
{
    private const float LandMinFall = 2.5f;    // m/s: gentler touchdowns are silent steps
    private const float TakeoffLocal = 1.5f, TakeoffRemote = 3f; // m/s of rise that count as a jump
    private const float Teleport = 40f;        // m/s of motion: a respawn or a placement, not a fairy
    private const float CooldownSeconds = 0.1f;
    private const float SpringStiffness = 180f, SpringDamping = 14f;
    private const float StretchAfterTakeoff = -3.2f, SquashOnLanding = 4f, StretchOnFlight = -1.5f;

    public Game Game { get; set; }

    /// <summary>How the model is deformed now: 0 at rest, positive squashed (wider and flatter), negative stretched.</summary>
    public float Squash => _squash;
    public int Takeoffs { get; private set; }
    public int Landings { get; private set; }
    public int Flights { get; private set; }
    public int DustBursts { get; private set; }

    // How springy each fairy is: Sumare bounces, Irupe floats, Jaru barely gives
    private static float Amplitude(FairyType type) => type switch
    {
        FairyType.Heavy => 0.7f,
        FairyType.Small => 1.25f,
        FairyType.Swift => 1f,
        _ => 0.6f,
    };

    private FairyCharacter _fairy;
    private CpuParticles3D _dust;
    private PhysicsRayQueryParameters3D _ray;
    private Vector3 _last;
    private bool _air, _flying;
    private float _airTime, _fall, _cool, _notFlying, _lastEnergy;
    private float _squash, _squashSpeed;

    public override void _Ready()
    {
        _fairy = GetParent<FairyCharacter>();
        _last = _fairy.GlobalPosition;
        _lastEnergy = _fairy.Energy;
        _dust = BuildDust(_fairy.Stats.Color);
        _fairy.AddChild(_dust);
    }

    private static CpuParticles3D BuildDust(Color tint)
    {
        var fade = new Gradient();
        fade.SetColor(0, new Color(1, 1, 1, 0.9f));
        fade.SetColor(1, new Color(1, 1, 1, 0));
        return new CpuParticles3D
        {
            Name = "Dust",
            Emitting = false,
            OneShot = true,
            Amount = 16,
            Lifetime = 0.7,
            Explosiveness = 1f,
            LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.25f,
            Direction = new Vector3(0, 0.35f, 0),
            Spread = 85f,
            InitialVelocityMin = 0.8f,
            InitialVelocityMax = 2f,
            Gravity = new Vector3(0, -2f, 0),
            DampingMin = 2.5f,
            DampingMax = 3.5f,
            ScaleAmountMin = 0.8f,
            ScaleAmountMax = 1.6f,
            Color = tint.Lerp(Colors.White, 0.5f),
            ColorRamp = fade,
            Mesh = new SphereMesh
            {
                Radius = 0.14f, Height = 0.28f, RadialSegments = 8, Rings = 4,
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    VertexColorUseAsAlbedo = true,
                },
            },
        };
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Max((float)delta, 0.0001f);
        var motion = (_fairy.GlobalPosition - _last) / dt;
        _last = _fairy.GlobalPosition;
        _cool -= dt;
        Spring(dt);
        if (motion.Length() > Teleport)
        {
            _air = _flying = false;
            _airTime = _fall = 0;
            return;
        }

        bool remote = _fairy.Role == ControlRole.Remote;
        // A remote fairy only shows where she is: running up or down a slope moves her vertically too, so her
        // ground is found with a short ray under her feet (a local one knows from her own physics)
        bool airborne = remote ? !GroundBelow() : !_fairy.IsOnFloor();
        float vy = remote ? motion.Y : _fairy.Velocity.Y;

        if (airborne && !_air && vy > (remote ? TakeoffRemote : TakeoffLocal) && _cool <= 0) Takeoff();
        if (airborne) { _airTime += dt; _fall = Mathf.Max(_fall, -vy); }
        else if (_air)
        {
            if (_fall >= LandMinFall && _airTime > 0.12f && _cool <= 0) Land(_fall);
            _flying = false;
            _airTime = _fall = 0;
        }
        _air = airborne;

        // Flying is the energy running down in the air
        float energy = _fairy.Energy;
        bool draining = airborne && energy < _lastEnergy - 0.0005f;
        _lastEnergy = energy;
        _notFlying = draining ? 0 : _notFlying + dt;
        if (draining && !_flying) { _flying = true; if (_cool <= 0) StartFlying(); }
        else if (_flying && _notFlying > 0.2f) _flying = false;
    }

    private bool GroundBelow()
    {
        // One query object, reused: a new one every frame is garbage the engine only finds at exit
        _ray ??= new PhysicsRayQueryParameters3D { Exclude = new Godot.Collections.Array<Rid> { _fairy.GetRid() } };
        _ray.From = _fairy.GlobalPosition + Vector3.Up * 0.1f;
        _ray.To = _ray.From + Vector3.Down * 0.45f;
        return _fairy.GetWorld3D().DirectSpaceState.IntersectRay(_ray).Count > 0;
    }

    private void Takeoff()
    {
        Takeoffs++;
        Cooldown();
        Burst(7, 0.5f);
        Kick(StretchAfterTakeoff);
        Play("jump", 0f);
    }

    private void Land(float fall)
    {
        Landings++;
        Cooldown();
        float k = Mathf.Clamp(fall / 12f, 0.25f, 1f);
        Burst(18, 0.5f + k);
        Kick(SquashOnLanding * k);
        Play("land", Mathf.Clamp(Mathf.LinearToDb(k), -12f, 0f));
        if (_fairy.Fairy == FairyType.Heavy && fall >= 5f) _fairy.Rig?.Shake(0.03f + 0.05f * k);
    }

    private void StartFlying()
    {
        Flights++;
        Cooldown();
        Burst(6, 0.4f);
        Kick(StretchOnFlight);
        Play("fly", -3f);
    }

    private void Cooldown() => _cool = CooldownSeconds;

    private void Kick(float impulse) => _squashSpeed += impulse * Amplitude(_fairy.Fairy);

    private void Burst(int amount, float speed)
    {
        DustBursts++;
        _dust.Amount = amount;
        _dust.InitialVelocityMin = speed * 0.6f;
        _dust.InitialVelocityMax = speed * 1.6f;
        _dust.GlobalPosition = _fairy.GlobalPosition + Vector3.Up * 0.05f;
        _dust.Restart();
        _dust.Emitting = true;
    }

    /// <summary>With her own timbre, or the frog's while it is the frog that leaps.</summary>
    private void Play(string what, float volumeDb) =>
        Game?.Sfx?.PlayAt($"{what}_{(_fairy.Riding >= 0 && what != "fly" ? "frog" : _fairy.Fairy.ToString().ToLowerInvariant())}", _fairy, volumeDb);

    /// <summary>A damped spring pulls the deformation back to nothing; the model is scaled around her feet.</summary>
    private void Spring(float dt)
    {
        _squashSpeed += (-SpringStiffness * _squash - SpringDamping * _squashSpeed) * dt;
        _squash = Mathf.Clamp(_squash + _squashSpeed * dt, -0.45f, 0.6f);
        if (Mathf.Abs(_squash) < 0.0005f && Mathf.Abs(_squashSpeed) < 0.005f) _squash = _squashSpeed = 0;
        _fairy.SetSquash(new Vector3(1f + 0.2f * _squash, 1f - 0.35f * _squash, 1f + 0.2f * _squash));
    }
}
