using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// The light of the forest as described in docs/ART.md: a low warm sun against cold ambient light,
/// depth fog, ground mist, glow only on bright things, fireflies and drifting pollen.
/// </summary>
public static class Atmosphere
{
    public const string DyingSky = "3B4A5A";
    public const string RestoredSky = "77B3A6";

    public static Environment Build(Node level, float fogDensity = 0.018f)
    {
        var sky = new Color(DyingSky);
        var environment = new Environment
        {
            BackgroundMode = Environment.BGMode.Color,
            BackgroundColor = sky,
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = new Color("7F93B5"),
            AmbientLightEnergy = 0.55f,
            TonemapMode = Environment.ToneMapper.Filmic,
            FogEnabled = true,
            FogLightColor = sky,
            FogDensity = fogDensity,
            GlowEnabled = true,
            GlowHdrThreshold = 1.1f,
            SsaoEnabled = true,
        };
        level.AddChild(new WorldEnvironment
        {
            Environment = environment,
            // The far world goes soft, as in a close-up photograph: it sells the insect scale
            CameraAttributes = new CameraAttributesPractical
            {
                DofBlurFarEnabled = true, DofBlurFarDistance = 36f, DofBlurFarTransition = 26f, DofBlurAmount = 0.06f,
            },
        });
        level.AddChild(new DirectionalLight3D
        {
            Name = "Sun",
            RotationDegrees = new Vector3(-28, 48, 0),
            LightColor = new Color("FFC68A"),
            LightEnergy = 1.5f,
            ShadowEnabled = true,
        });
        return environment;
    }

    /// <summary>The restored sky: morning light and a thinner fog.</summary>
    public static void Bloom(Node owner, Environment environment, float fogDensity, double seconds)
    {
        var sky = new Color(RestoredSky);
        var tween = owner.CreateTween().SetParallel();
        tween.TweenProperty(environment, "background_color", sky, seconds);
        tween.TweenProperty(environment, "fog_light_color", sky, seconds);
        tween.TweenProperty(environment, "ambient_light_color", new Color("8FAE9F"), seconds);
        tween.TweenProperty(environment, "fog_density", fogDensity, seconds);
    }

    /// <summary>Gold fireflies plus teal and pink pollen: the magic still left in the forest.</summary>
    public static void Magic(Node level, Vector3 center, Vector3 extents, int count)
    {
        Motes(level, center, extents, count, "FFD36B", 0.04f, 3f);
        Motes(level, center, extents, count / 2, "7FF2D8", 0.028f, 2.4f);
        Motes(level, center, extents, count / 2, "F7A6E0", 0.025f, 2.2f);
    }

    /// <summary>Soft patches of mist creeping over the ground.</summary>
    public static void Mist(Node level, Vector3 center, Vector3 extents, int count)
    {
        var fade = new Gradient
        {
            Offsets = new[] { 0f, 1f },
            Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0) },
        };
        var puff = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            ParticlesAnimHFrames = 1,
            ParticlesAnimVFrames = 1,
            VertexColorUseAsAlbedo = true, // the particle ramp fades each puff in and out
            AlbedoColor = new Color(0.72f, 0.82f, 0.95f, 0.13f),
            AlbedoTexture = new GradientTexture2D
            {
                Gradient = fade,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(0.5f, 0f),
            },
            // No hard line where a puff cuts into the ground
            ProximityFadeEnabled = true,
            ProximityFadeDistance = 1.2f,
        };
        level.AddChild(new CpuParticles3D
        {
            Position = center,
            Amount = count,
            Lifetime = 20,
            Preprocess = 20,
            Mesh = new QuadMesh { Size = new Vector2(9, 2.6f), Material = puff },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = extents,
            Gravity = Vector3.Zero,
            Direction = new Vector3(1, 0, 0.3f),
            Spread = 25,
            InitialVelocityMin = 0.1f,
            InitialVelocityMax = 0.35f,
            ColorRamp = FadeInOut(),
        });
    }

    private static void Motes(Node level, Vector3 center, Vector3 extents, int count, string hex, float radius, float energy)
    {
        var color = new Color(hex);
        var glow = new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = energy,
        };
        level.AddChild(new CpuParticles3D
        {
            Position = center,
            Amount = count,
            Lifetime = 8,
            Preprocess = 8,
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 4, Rings = 2, Material = glow },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = extents,
            Gravity = Vector3.Zero,
            Direction = Vector3.Up,
            Spread = 180,
            InitialVelocityMin = 0.05f,
            InitialVelocityMax = 0.35f,
        });
    }

    private static Gradient FadeInOut()
    {
        var ramp = new Gradient();
        ramp.Offsets = new[] { 0f, 0.25f, 0.75f, 1f };
        ramp.Colors = new[] { new Color(1, 1, 1, 0), Colors.White, Colors.White, new Color(1, 1, 1, 0) };
        return ramp;
    }
}
