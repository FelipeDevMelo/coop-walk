using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// The light of the forest as described in docs/ART.md: a low warm sun against cold ambient light,
/// depth fog, glow only on bright things, and fireflies.
/// </summary>
public static class Atmosphere
{
    public const string DyingSky = "3B4A5A";
    public const string RestoredSky = "77B3A6";

    public static Environment Build(Node level)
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
            FogDensity = 0.018f,
            GlowEnabled = true,
            GlowHdrThreshold = 1.1f,
            SsaoEnabled = true,
        };
        level.AddChild(new WorldEnvironment { Environment = environment });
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

    public static void Fireflies(Node level, Vector3 center, Vector3 extents, int count)
    {
        var glow = new StandardMaterial3D
        {
            AlbedoColor = new Color("FFD36B"),
            EmissionEnabled = true,
            Emission = new Color("FFD36B"),
            EmissionEnergyMultiplier = 3f,
        };
        level.AddChild(new CpuParticles3D
        {
            Position = center,
            Amount = count,
            Lifetime = 8,
            Preprocess = 8,
            Mesh = new SphereMesh { Radius = 0.035f, Height = 0.07f, RadialSegments = 4, Rings = 2, Material = glow },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = extents,
            Gravity = Vector3.Zero,
            Direction = Vector3.Up,
            Spread = 180,
            InitialVelocityMin = 0.05f,
            InitialVelocityMax = 0.3f,
        });
    }
}
