using CoopWalk.Levels.Art;
using Godot;

namespace CoopWalk.UI;

/// <summary>
/// The lobby's 3D scene: the four fairies at the Mother Tree's feet on a moonlit night, each on her own
/// perch. A fairy nobody has chosen is dried up like the forest; choosing her makes her bloom. Only the
/// picture is here: <see cref="LobbyView"/> tells it who is chosen.
/// </summary>
public partial class FairyStage : Node3D
{
    private const float BloomPerSecond = 1.6f;

    // In the order of FairyType: where each stands, and the size that keeps their differences but lets all be read
    private static readonly (Vector3 At, float Scale, float Turn)[] Places =
    {
        (new(-4.35f, 0, 0.3f), 1.3f, 0.22f),
        (new(-1.45f, 0.88f, -0.4f), 0.92f, 0.08f),
        (new(1.45f, 0.42f, -0.4f), 1.08f, -0.08f),
        (new(4.35f, 0.12f, 0.3f), 1.2f, -0.22f),
    };

    private readonly ToonFairyModel[] _fairies = new ToonFairyModel[FairyCatalog.Count];
    private readonly SpotLight3D[] _lights = new SpotLight3D[FairyCatalog.Count];
    private readonly CpuParticles3D[] _petals = new CpuParticles3D[FairyCatalog.Count];
    private readonly float[] _wanted = new float[FairyCatalog.Count];
    private Camera3D _camera;

    public override void _Ready()
    {
        BuildNight();
        BuildClearing();
        for (int i = 0; i < FairyCatalog.Count; i++) AddFairy(i);
        _camera = new Camera3D { Fov = 30, Position = new Vector3(0, 2.75f, 15.2f) };
        AddChild(_camera);
        _camera.LookAt(new Vector3(0, 1.15f, 0));
    }

    /// <summary>How alive a fairy looks: 0 dried up, 1 in bloom (chosen), in between while someone looks at her.</summary>
    public void SetLife(FairyType fairy, float life, bool atOnce = false)
    {
        int i = (int)fairy;
        float withered = 1 - life;
        if (!atOnce && life >= 1 && _wanted[i] > 0) _petals[i].Restart();
        _wanted[i] = withered;
        if (atOnce) _fairies[i].Withered = withered;
    }

    /// <summary>A point over a fairy's head (or at her feet), on the screen.</summary>
    public Vector2 OnScreen(FairyType fairy, float height)
    {
        var (at, scale, _) = Places[(int)fairy];
        return _camera.UnprojectPosition(at + Vector3.Up * height * scale);
    }

    /// <summary>Moves the stage on by a frame. Not _Process, so that the photo booth can film at its own pace.</summary>
    public void Advance(float dt)
    {
        for (int i = 0; i < _fairies.Length; i++)
        {
            var fairy = _fairies[i];
            fairy.Withered = Mathf.MoveToward(fairy.Withered, _wanted[i], dt * BloomPerSecond);
            fairy.Idle(dt * (1 - 0.8f * fairy.Withered)); // dried up, she barely moves
            _lights[i].LightEnergy = Mathf.Lerp(7f, 0.6f, fairy.Withered);
        }
    }

    // ---------------------------------------------------------------- the picture

    private void AddFairy(int i)
    {
        var (at, scale, turn) = Places[i];
        ToonFairyModel fairy = (FairyType)i switch
        {
            FairyType.Heavy => new JaruModel(),
            FairyType.Small => new SumareModel(),
            FairyType.Swift => new IpeModel(),
            _ => new IrupeModel(),
        };
        fairy.Position = at;
        fairy.Scale = Vector3.One * scale;
        fairy.Rotation = new Vector3(0, Mathf.Pi + turn, 0); // models face -Z, the camera is on +Z
        AddChild(fairy);
        fairy.Withered = _wanted[i] = 1;
        _fairies[i] = fairy;

        // The light that finds her when she is chosen
        var light = _lights[i] = new SpotLight3D
        {
            LightColor = new Color("FFDFA8"), SpotRange = 9, SpotAngle = 17, SpotAngleAttenuation = 0.7f,
            Position = at + new Vector3(at.X > 0 ? 1.6f : -1.6f, 5.2f, 4.4f),
        };
        AddChild(light);
        light.LookAt(at + new Vector3(0, 0.9f, 0));

        var color = FairyCatalog.Get((FairyType)i).Color;
        var petals = _petals[i] = new CpuParticles3D
        {
            Position = at + new Vector3(0, 1.1f * scale, 0), Emitting = false, OneShot = true, Explosiveness = 0.9f,
            Amount = 34, Lifetime = 1.6f, Mesh = new QuadMesh { Size = new Vector2(0.13f, 0.08f) },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.5f,
            Direction = Vector3.Up, Spread = 80, InitialVelocityMin = 1.2f, InitialVelocityMax = 3.2f,
            Gravity = new Vector3(0, -1.6f, 0), DampingMin = 0.6f, DampingMax = 1.6f,
            AngleMax = 360, AngularVelocityMin = -200, AngularVelocityMax = 200, Color = color.Lightened(0.25f),
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            },
        };
        AddChild(petals);
    }

    private void BuildNight()
    {
        var sky = new Color("22344c");
        AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color, BackgroundColor = sky,
                AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = new Color("6F8BC0"),
                AmbientLightEnergy = 0.5f, TonemapMode = Environment.ToneMapper.Filmic,
                FogEnabled = true, FogLightColor = sky, FogDensity = 0.012f,
                GlowEnabled = true, GlowHdrThreshold = 1.1f, SsaoEnabled = true,
            },
        });
        AddChild(new DirectionalLight3D
        {
            Name = "Moon", RotationDegrees = new Vector3(-38, -42, 0), LightColor = new Color("AFC8F2"),
            LightEnergy = 0.95f, ShadowEnabled = true,
        });
    }

    /// <summary>The title screen's crescent, hung in the sky behind everything.</summary>
    private void AddMoon(Vector3 at)
    {
        static StandardMaterial3D Flat(string color) => new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(color), DisableFog = true,
        };
        // The outer edge, then back along the inner one
        const int steps = 40;
        var shape = new Vector2[steps * 2];
        for (int i = 0; i < steps; i++)
        {
            float a = Mathf.Lerp(0.62f, Mathf.Tau - 0.62f, i / (steps - 1f));
            shape[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.7f;
            float b = Mathf.Lerp(Mathf.Tau - 0.98f, 0.98f, i / (steps - 1f));
            shape[steps + i] = new Vector2(0.55f + 1.19f * Mathf.Cos(b), 1.19f * Mathf.Sin(b));
        }
        var moon = new CsgPolygon3D { Polygon = shape, Depth = 0.05f, Material = Flat("f4efdc"), Position = at, RotationDegrees = new Vector3(0, 0, 32) };
        AddChild(moon);
    }

    private void BuildClearing()
    {
        // A fixed seed: the same clearing every time
        var random = new RandomNumberGenerator { Seed = 5 };
        float Turn() => random.RandfRange(0, Mathf.Tau);
        var kit = new ForestKit();
        kit.Place(this, "ground_square", new Vector3(0, 0, 0));
        kit.Place(this, "colossus", new Vector3(0, 0, -17));

        // The tree is still alive at her heart
        AddChild(new OmniLight3D
        {
            Position = new Vector3(0, 2.2f, -9.4f), LightColor = new Color("FFC46B"), LightEnergy = 5, OmniRange = 13,
        });
        AddMoon(new Vector3(8.3f, 8.1f, -24));

        // Perches: a mushroom for the smallest, a stone and a slab for the others
        kit.Place(this, "mushroom", new Vector3(-1.45f, 0, -0.4f), 0.6f, 0.95f);
        kit.Place(this, "rock", new Vector3(1.45f, -0.12f, -0.4f), 0.9f, 0.62f);
        kit.Place(this, "rock", new Vector3(-6.3f, 0, -1.2f), 0.3f, 0.9f);
        kit.Place(this, "mandacaru", new Vector3(-7.9f, 0, -3.4f), 0.5f, 0.62f);
        kit.Place(this, "flower", new Vector3(7.6f, 0, -2.8f), 0.4f, 4.2f);
        kit.Place(this, "mushroom", new Vector3(6.4f, 0, -1.6f), 2f, 1.3f);

        foreach (float side in new[] { -1f, 1f })
            for (float x = 8.5f; x < 17; x += 2.1f)
            {
                kit.Place(this, "blade_clump", new Vector3(side * x, 0, random.RandfRange(-9f, -4f)), Turn(), random.RandfRange(3f, 4.4f));
                kit.Place(this, "moss", new Vector3(side * x, 0, random.RandfRange(-6f, -3f)), Turn(), random.RandfRange(2f, 3.5f));
            }
        foreach (float x in new[] { -17f, 16f }) kit.Place(this, "dead_tree", new Vector3(x, 0, -14), Turn(), 5.5f);
        for (int i = 0; i < 70; i++)
        {
            var at = new Vector3(random.RandfRange(-10, 10), 0, random.RandfRange(-4.5f, 5f));
            kit.Place(this, "grass_tuft", at, Turn(), random.RandfRange(0.35f, 0.8f));
        }
        for (int i = 0; i < 4; i++)
            kit.Place(this, "fallen_leaf", new Vector3(random.RandfRange(-8, 8), 0.02f, random.RandfRange(0.8f, 4.5f)), Turn(), random.RandfRange(0.9f, 1.7f));

        Atmosphere.Magic(this, new Vector3(0, 3, -7), new Vector3(12, 3, 4.5f), 40);
        Atmosphere.Mist(this, new Vector3(0, 0.5f, -5), new Vector3(14, 0.2f, 3), 16);
    }
}
