using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The first real level: the fairies arrive on an overlook and see a colossal dead mandacaru far away,
/// with the sprout glowing in its crown. The trail crosses a canyon, climbs a cliff, passes a palisade
/// and ends up the cactus itself. First pass: the obstacles are walkable, their puzzles come later.
/// </summary>
public partial class MandacaruLevel : CodeLevel
{
    private const float DyingFog = 0.0032f, RestoredFog = 0.0014f;

    // Dead: heavy purple dusk and skinny black branches. Restored: blue sky, pale earth, grey branches.
    private readonly ForestKit _kit = new(new()
    {
        ["Bark"] = ("1C1516", "8A7C70"),
        ["Foliage"] = ("34301C", "C2A66C"),
        ["Rock"] = ("47424A", "A9A096"),
        ["Cactus"] = ("3D3A22", "6F8F3F"),
    }, bareTrees: true);
    private readonly StandardMaterial3D _earth = new() { AlbedoColor = new Color("5A4942"), Roughness = 1f };
    private ProceduralSkyMaterial _sky;
    private DirectionalLight3D _sun;
    private Colossus _colossus;

    public override bool IsInCaatinga(Vector3 position) => true;

    public override void _Ready()
    {
        DisplayName = "Mandacaru";
        Tagline = "the dry forest";

        BuildLight();
        Terrain.Build(this, _earth);
        Dressing.Build(this, _kit);
        AddChild(new Marker3D { Name = "Spawn", Position = Terrain.On(0, 4) + Vector3.Up * 0.3f });

        BuildBridge();
        BuildStairs();
        BuildPalisade();

        var foot = Terrain.OnPath(-255);
        _colossus = new Colossus { Name = "Colossus", Position = foot };
        AddChild(_colossus);
        var crown = foot + Vector3.Up * Colossus.CrownHeight;
        AddChild(new Sprout { Name = "Sprout", Position = crown });
        AddChild(new OmniLight3D { Position = crown + Vector3.Up * 6, LightColor = new Color("9DFF9A"), LightEnergy = 7f, OmniRange = 42f });
        AddChild(new MeshInstance3D
        {
            Name = "SproutBeacon", // a soft haze of light, so the sprout reads from the overlook
            Position = crown + Vector3.Up * 2.2f,
            Mesh = new SphereMesh
            {
                Radius = 3.2f, Height = 6.4f,
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoColor = new Color(0.8f, 2.6f, 0.8f, 0.42f),
                    DisableFog = true,
                },
            },
        });

        AddChild(new Checkpoint { Name = "CheckpointCanyon", Order = 1, Position = Terrain.On(21, -128) });
        AddChild(new Checkpoint { Name = "CheckpointGate", Order = 2, Position = Terrain.OnPath(-215) });
        BuildBounds();
        base._Ready();
    }

    public override void Restore()
    {
        const double seconds = 3.0;
        _kit.Bloom(this, seconds);
        _colossus.Bloom(seconds);
        GetNode<MeshInstance3D>("SproutBeacon").Visible = false;
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(_earth, "albedo_color", new Color("B89872"), seconds);
        tween.TweenProperty(_sky, "sky_top_color", new Color("2F78D6"), seconds);
        tween.TweenProperty(_sky, "sky_horizon_color", new Color("A9D4F2"), seconds);
        tween.TweenProperty(_sky, "ground_horizon_color", new Color("A9D4F2"), seconds);
        tween.TweenProperty(_sky, "ground_bottom_color", new Color("8D7A60"), seconds);
        tween.TweenProperty(Environment, "ambient_light_color", new Color("B9CFE6"), seconds);
        tween.TweenProperty(Environment, "fog_light_color", new Color("CFE3F2"), seconds);
        tween.TweenProperty(Environment, "fog_density", RestoredFog, seconds);
        tween.TweenProperty(Environment, "fog_sky_affect", 0f, seconds);
        tween.TweenProperty(_sun, "light_color", new Color("FFF0D0"), seconds);
        tween.TweenProperty(_sun, "rotation_degrees", new Vector3(-48, 55, 0), seconds);
    }

    private void BuildLight()
    {
        _sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color("0D0B12"), SkyHorizonColor = new Color("4A3D47"),
            GroundHorizonColor = new Color("4A3D47"), GroundBottomColor = new Color("0D0B0C"),
        };
        Environment = new Environment
        {
            BackgroundMode = Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky },
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = new Color("5D5068"),
            AmbientLightEnergy = 0.75f,
            TonemapMode = Environment.ToneMapper.Filmic,
            GlowEnabled = true,
            GlowIntensity = 0.7f,
            GlowBloom = 0.04f,
            GlowHdrThreshold = 0.95f,
            SsaoEnabled = true,
            FogEnabled = true,
            FogLightColor = new Color("393039"),
            FogDensity = DyingFog,
            FogSkyAffect = 0.4f,
        };
        AddChild(new WorldEnvironment { Environment = Environment });
        _sun = new DirectionalLight3D
        {
            Name = "Sun",
            RotationDegrees = new Vector3(-28, 55, 0),
            LightColor = new Color("A58A80"),
            LightEnergy = 0.95f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 260,
        };
        AddChild(_sun);
    }

    /// <summary>A plank bridge over the canyon. Becomes the throw puzzle later.</summary>
    private void BuildBridge()
    {
        var wood = Props.Rough(new Color("5B4433"), 0.5f);
        Vector3 south = Terrain.OnPath(-99), north = Terrain.OnPath(-127);
        south.Y = north.Y = 0; // valley floor on both sides
        var along = north - south;
        var basis = Basis.LookingAt(along.Normalized(), Vector3.Up);
        var deck = new Vector3(5.5f, 0.6f, along.Length());
        var place = new Transform3D(basis, (south + north) / 2 + Vector3.Down * 0.22f);
        var body = new StaticBody3D { Name = "Bridge", Transform = place, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = deck } });
        AddChild(body);
        int planks = (int)(deck.Z / 1.1f);
        for (int i = 0; i < planks; i++)
        {
            var local = new Vector3(0, i % 3 * 0.03f, (i + 0.5f) * deck.Z / planks - deck.Z / 2);
            AddChild(new MeshInstance3D
            {
                Transform = place * new Transform3D(new Basis(Vector3.Up, (i % 5 - 2) * 0.035f), local),
                Mesh = new BoxMesh { Size = new Vector3(deck.X, deck.Y, 0.92f) },
                MaterialOverride = wood,
            });
            if (i % 4 != 0) continue;
            foreach (float side in new[] { -1f, 1f })
                AddChild(new MeshInstance3D
                {
                    Transform = place * new Transform3D(Basis.Identity, local + new Vector3(side * (deck.X / 2 + 0.15f), 1f, 0)),
                    Mesh = new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.2f, Height = 2.6f, RadialSegments = 6 },
                    MaterialOverride = wood,
                });
        }
    }

    /// <summary>Rock ledges up the cliff, each one a jump any fairy can make. Becomes Swift's branches later.</summary>
    private void BuildStairs()
    {
        const int steps = 16;
        const float depth = 1.7f, front = -129f;
        float rise = Terrain.PlateauHeight / steps;
        for (int i = 0; i < steps; i++)
        {
            float top = (i + 1) * rise;
            float length = i == steps - 1 ? 4f : depth;
            var size = new Vector3(13, top + 1, length);
            var at = new Vector3(19, top - size.Y / 2, front - i * depth - length / 2);
            Box($"Ledge{i}", at, size, _earth);
        }
    }

    /// <summary>The palisade across the plateau, open in the middle until its puzzle exists.</summary>
    private void BuildPalisade()
    {
        var wood = Props.Rough(new Color("46332B"), 0.5f);
        const float z = -205f, gap = 4f;
        float gate = Terrain.PathX(z);
        for (float x = -150; x < 150; x += 1.5f)
        {
            if (Mathf.Abs(x - gate) < gap) continue;
            float height = 9f + Mathf.PosMod(x * 1.7f, 2.2f);
            AddChild(new MeshInstance3D
            {
                Position = Terrain.On(x, z) + Vector3.Up * (height / 2 - 1),
                Mesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.8f, Height = height, RadialSegments = 6 },
                MaterialOverride = wood,
            });
        }
        float left = gate - gap + 150, right = 150 - gate - gap;
        Solid(new Vector3(-150 + left / 2, Terrain.PlateauHeight + 8, z), new BoxShape3D { Size = new Vector3(left, 20, 1.4f) });
        Solid(new Vector3(150 - right / 2, Terrain.PlateauHeight + 8, z), new BoxShape3D { Size = new Vector3(right, 20, 1.4f) });
    }

    private void BuildBounds()
    {
        foreach (float side in new[] { -1f, 1f })
            Solid(new Vector3(side * 150, 60, -135), new BoxShape3D { Size = new Vector3(2, 240, 370) });
        Solid(new Vector3(0, 60, 36), new BoxShape3D { Size = new Vector3(300, 240, 2) });
        Solid(new Vector3(0, 60, -310), new BoxShape3D { Size = new Vector3(300, 240, 2) });
    }
}
