using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels;

/// <summary>
/// A corner of the hub with the real art direction applied, to approve the look before the whole
/// hub is built: ground, Mother Tree, plants, rocks, light and fog. No puzzles.
/// </summary>
public partial class StyleLab : CodeLevel
{
    private static readonly Vector3 TreeAt = new(0, 0, -6);
    private const float Radius = 22f;

    private readonly ForestKit _kit = new();

    public override void _Ready()
    {
        DisplayName = "Style lab";
        Tagline = "art test";
        Environment = Atmosphere.Build(this);
        AddChild(new Marker3D { Name = "Spawn", Position = new Vector3(0, 0.2f, 12) });
        BuildCollision();
        Dress();
        base._Ready();
    }

    public override void Restore()
    {
        _kit.Bloom(this, 3.0);
        var sky = new Color(Atmosphere.RestoredSky);
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(Environment, "background_color", sky, 3.0);
        tween.TweenProperty(Environment, "fog_light_color", sky, 3.0);
        tween.TweenProperty(Environment, "ambient_light_color", new Color("8FAE9F"), 3.0);
        tween.TweenProperty(Environment, "fog_density", 0.009f, 3.0);
    }

    /// <summary>Collision is separate from the art: a flat floor, the trunk and an invisible edge.</summary>
    private void BuildCollision()
    {
        Solid(new Vector3(0, -0.5f, 0), new BoxShape3D { Size = new Vector3(Radius * 2, 1, Radius * 2) });
        Solid(TreeAt + new Vector3(0, 6, 0), new CylinderShape3D { Radius = 2.6f, Height = 12 });
        foreach (float side in new[] { -1f, 1f })
        {
            Solid(new Vector3(side * (Radius + 0.5f), 6, 0), new BoxShape3D { Size = new Vector3(1, 12, Radius * 2) });
            Solid(new Vector3(0, 6, side * (Radius + 0.5f)), new BoxShape3D { Size = new Vector3(Radius * 2, 12, 1) });
        }
    }

    private void Solid(Vector3 position, Shape3D shape)
    {
        var body = new StaticBody3D { Position = position };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = shape });
        AddChild(body);
    }

    private void Dress()
    {
        // A fixed seed: every peer builds the same forest
        var random = new RandomNumberGenerator { Seed = 7 };
        _kit.Place(this, "ground", Vector3.Zero, scale: 1.2f);
        _kit.Place(this, "mother_tree", TreeAt);

        // A ring of dead trees closes the clearing; the fog turns the far ones into silhouettes
        for (int i = 0; i < 42; i++)
        {
            float angle = Mathf.Tau * i / 42 + random.RandfRange(-0.06f, 0.06f);
            float distance = random.RandfRange(20.5f, 29f);
            _kit.Place(this, "dead_tree", new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance,
                random.RandfRange(0, Mathf.Tau), random.RandfRange(0.9f, 1.9f));
        }

        Scatter(random, "grass_tuft", 420, 4f, 20f, 0.7f, 1.5f);
        Scatter(random, "rock", 28, 8f, 20f, 0.3f, 1.2f);
        Scatter(random, "mandacaru", 9, 13f, 20f, 0.6f, 1.1f);

        Atmosphere.Fireflies(this, TreeAt + new Vector3(0, 3, 4), new Vector3(8, 2.5f, 7), 70);
        AddChild(new OmniLight3D
        {
            Position = TreeAt + new Vector3(0, 2.5f, 4.5f),
            LightColor = new Color("FFD36B"),
            LightEnergy = 1.6f,
            OmniRange = 9f,
        });
    }

    private void Scatter(RandomNumberGenerator random, string model, int count, float near, float far, float small, float big)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = random.RandfRange(0, Mathf.Tau);
            float distance = random.RandfRange(near, far);
            var at = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            if (at.DistanceTo(TreeAt) < 4.5f) continue; // keep the trunk and its roots clear
            _kit.Place(this, model, at, random.RandfRange(0, Mathf.Tau), random.RandfRange(small, big));
        }
    }
}
