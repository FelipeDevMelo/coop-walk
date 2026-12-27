using Godot;
using System.Collections.Generic;
using System.Linq;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The first real level: the fairies arrive on an overlook and see a colossal dead mandacaru far away,
/// with the sprout glowing in its crown. The trail crosses a canyon (<see cref="Valley"/>), where
/// an old cactus gives Jaru the spines to cling with (<see cref="OldMandacaru"/>), climbs a cliff
/// (<see cref="Cliff"/>), passes a palisade (<see cref="Palisade"/>) and ends up the cactus itself, whose
/// climb has its first puzzle (<see cref="Nest"/>). Optional loops leave the trail (<see cref="Detours"/>).
/// It is Level 1 of the forest: the Forest places it north of the hub (see <see cref="Embedded"/>), and it
/// can also be hosted on its own for quick tests.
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
    private Tween _clearing;
    private bool _restored;

    private readonly List<HealingZone> _zones = new();

    public override bool IsInCaatinga(Vector3 position) => true;
    public override bool IsAlive(Vector3 position, float margin) => _restored || _zones.Any(z => z.Covers(position, margin));

    /// <summary>
    /// Part of the forest: the hub owns the sun and the world's sky, so this level keeps its dusk as an
    /// environment that the hub gives to cameras out here (<see cref="AreaEnvironment"/>), its ground
    /// stops at the hub and the hub closes the south side.
    /// </summary>
    public bool Embedded { get; init; }

    /// <summary>This area's sky, fog and ambient light, for the cameras in it.</summary>
    public Environment AreaEnvironment => Environment;

    /// <summary>The hub's floor is this level's overlook height: the forest places the level this far down.</summary>
    public const float HubDrop = Terrain.OverlookHeight;

    public override void _Ready()
    {
        DisplayName = "Mandacaru";
        Tagline = "the dry forest";

        ToonWorld.SetRestored(_earth, new Color("B89872"));
        BuildLight();
        Terrain.Build(this, _earth, Embedded ? 12 : 46);
        Dressing.Build(this, _kit);
        AddChild(new Marker3D { Name = "Spawn", Position = Terrain.On(0, 4) + Vector3.Up * 0.3f });

        Valley.Build(this, _kit);
        Cliff.Build(this, _kit);
        Palisade.Build(this, _kit);
        PaintedCave.Build(this, _kit, _earth);
        FallenCactus.Build(this, _kit);
        Spring.Build(this);
        Lajedo.Build(this, _kit);
        OldMandacaru.Build(this, _kit);

        var foot = Terrain.On(Terrain.ColossusFoot.X, Terrain.ColossusFoot.Y);
        _colossus = new Colossus { Name = "Colossus", Position = foot };
        AddChild(_colossus);
        Nest.Build(this, foot);
        var crown = foot + Vector3.Up * Colossus.CrownHeight;
        AddChild(new Sprout { Name = "Sprout", Position = crown });
        AddChild(new OmniLight3D { Position = crown + Vector3.Up * 6, LightColor = new Color("9DFF9A"), LightEnergy = 7f, OmniRange = 42f });
        AddChild(new MeshInstance3D
        {
            Name = "SproutBeacon", // a soft haze of light, so the sprout reads from the overlook
            Position = crown + Vector3.Up * 5f, // above the rim, which would hide it from the trail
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

        // Each only once the puzzle before it is solved: Jaru can throw Sumare over the canyon and up the
        // cliff, and the respawn must not then carry the rest of the group along.
        foreach (var (name, order, at, trigger) in new[]
        {
            ("CheckpointCave", 1, PaintedCave.Porch, ""),
            ("CheckpointCanyon", 2, Terrain.On(21, -128), "../Bridge"),
            ("CheckpointCliff", 3, Terrain.On(Cliff.StairX, -160), "../CliffStair"),
            ("CheckpointGate", 4, Terrain.OnPath(-215), "../PalisadeGate"),
            ("CheckpointNest", 5, foot + Nest.Landing, "../NestSteps"),
        })
            AddChild(new Checkpoint
            {
                Name = name, Order = order, Position = at,
                Triggers = trigger == "" ? new() : new Godot.Collections.Array<NodePath> { new NodePath(trigger) },
            });
        BuildHealing();
        BuildBounds();
        base._Ready();
    }

    public override void Restore()
    {
        const double seconds = 3.0;
        _restored = true;
        _clearing?.Kill();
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
        if (_sun == null) return;
        tween.TweenProperty(_sun, "light_color", new Color("FFF0D0"), seconds);
        tween.TweenProperty(_sun, "rotation_degrees", new Vector3(-48, 55, 0), seconds);
    }

    public override void _ExitTree() => _clearing?.Kill();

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
        if (Embedded) return;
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

    /// <summary>
    /// The area heals as the group goes: each big puzzle brings the stretch around it back, colors and
    /// flowers, and the sky clears a little. The sprout then restores everything.
    /// </summary>
    private void BuildHealing()
    {
        var zones = new[]
        {
            ("HealValley", new Vector2(-10, -56), 76f, "../Bridge"),
            ("HealCliff", new Vector2(24, -160), 52f, "../CliffStair"),
            ("HealGate", new Vector2(-12, -224), 46f, "../PalisadeGate"),
            ("HealColossus", Terrain.ColossusFoot, 42f, "../NestSteps"),
            ("HealOld", OldMandacaru.Center, 34f, "../SpineFruit"),
        };
        for (int i = 0; i < zones.Length; i++)
        {
            var (name, at, radius, trigger) = zones[i];
            var zone = new HealingZone { Name = name, Slot = i, Radius = radius, Trigger = trigger, Position = Terrain.On(at.X, at.Y) };
            Dressing.Flowers(zone, _kit, at, radius, (ulong)(60 + i));
            zone.HealedNow += ClearSky;
            AddChild(zone);
            _zones.Add(zone);
        }
    }

    /// <summary>One puzzle closer: the dusk lifts part of the way to the restored sky.</summary>
    private void ClearSky()
    {
        if (_restored) return;
        const float share = 0.22f;
        const double seconds = 4.0;
        var tween = _clearing = CreateTween().SetParallel();
        void Toward(GodotObject target, string property, Color goal) =>
            tween.TweenProperty(target, property, target.Get(property).AsColor().Lerp(goal, share), seconds);
        Toward(_sky, "sky_top_color", new Color("2F78D6"));
        Toward(_sky, "sky_horizon_color", new Color("A9D4F2"));
        Toward(_sky, "ground_horizon_color", new Color("A9D4F2"));
        Toward(Environment, "ambient_light_color", new Color("B9CFE6"));
        Toward(Environment, "fog_light_color", new Color("CFE3F2"));
        tween.TweenProperty(Environment, "fog_density", Mathf.Lerp(Environment.FogDensity, RestoredFog, share), seconds);
    }

    private void BuildBounds()
    {
        foreach (float side in new[] { -1f, 1f })
            Solid(new Vector3(side * 150, 60, -135), new BoxShape3D { Size = new Vector3(2, 240, 370) });
        if (!Embedded) Solid(new Vector3(0, 60, 36), new BoxShape3D { Size = new Vector3(300, 240, 2) });
        else foreach (float side in new[] { -1f, 1f }) // beside the hub, whose own walls close the middle
            Solid(new Vector3(side * 85.5f, 60, 11.5f), new BoxShape3D { Size = new Vector3(129, 240, 1) });
        Solid(new Vector3(0, 60, -310), new BoxShape3D { Size = new Vector3(300, 240, 2) });
    }
}
