using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels;

/// <summary>
/// A test of the insect scale: the fairies keep their size and the world around them is giant, so
/// grass is a bamboo thicket and a fallen leaf is a square. Paths stay open and low so players and
/// objects are always readable; the dense, tall growth is at the sides.
/// </summary>
public partial class StyleLab : CodeLevel
{
    private static readonly Vector3 TreeAt = new(0, 0, -30);
    private const float TreeScale = 3.2f;
    private const float Radius = 30f;
    private const float PathHalfWidth = 5f;

    private readonly ForestKit _kit = new();
    private readonly RandomNumberGenerator _random = new() { Seed = 7 }; // same forest on every peer

    public override void _Ready()
    {
        DisplayName = "Style lab";
        Tagline = "insect scale test";
        Environment = Atmosphere.Build(this, 0.012f);
        // The far world goes soft, as in a close-up photograph
        GetNode<WorldEnvironment>("Sky").CameraAttributes = new CameraAttributesPractical
        {
            DofBlurFarEnabled = true, DofBlurFarDistance = 28f, DofBlurFarTransition = 22f, DofBlurAmount = 0.07f,
        };
        AddChild(new Marker3D { Name = "Spawn", Position = new Vector3(0, 0.2f, 20) });
        BuildCollision();
        Dress();
        base._Ready();
    }

    public override void Restore()
    {
        _kit.Bloom(this, 3.0);
        Atmosphere.Bloom(this, Environment, 0.006f, 3.0);
    }

    /// <summary>A flat floor and an invisible edge; the big shapes get their own collision.</summary>
    private void BuildCollision()
    {
        Solid(new Vector3(0, -0.5f, 0), new BoxShape3D { Size = new Vector3(Radius * 2, 1, Radius * 2) });
        foreach (float side in new[] { -1f, 1f })
        {
            Solid(new Vector3(side * (Radius + 0.5f), 6, 0), new BoxShape3D { Size = new Vector3(1, 12, Radius * 2) });
            Solid(new Vector3(0, 6, side * (Radius + 0.5f)), new BoxShape3D { Size = new Vector3(Radius * 2, 12, 1) });
        }
    }

    private void Dress()
    {
        _kit.Place(this, "ground", Vector3.Zero, scale: 1.7f);

        // The Mother Tree: only its foot fits in view, and its roots are hills to climb
        ForestKit.Solidify(_kit.Place(this, "mother_tree", TreeAt, scale: TreeScale));

        // Other trees are walls of bark far away, their crowns lost in the mist
        for (int i = 0; i < 18; i++)
            Ring("dead_tree", i, 18, 33f, 42f, 4f, 6.5f);

        // Grass like a bamboo thicket around the edges, ankle-high tufts on the open ground
        Scatter("blade_clump", 230, PathHalfWidth + 7f, Radius, 5f, 9f);
        Scatter("blade_clump", 90, PathHalfWidth + 1f, PathHalfWidth + 9f, 1.8f, 3.5f);
        Scatter("grass_tuft", 160, 0f, Radius, 0.8f, 1.6f);

        // Fallen leaves as big as a courtyard, moss hills, pebbles that are boulders
        Scatter("fallen_leaf", 26, 2f, Radius, 3f, 7f, height: 0.03f);
        Scatter("moss", 34, PathHalfWidth, Radius, 2f, 5f);
        Scatter("rock", 14, PathHalfWidth + 2f, Radius - 3f, 1.5f, 3.5f, solid: true);

        // Landmarks beside the path: mushrooms, blossoms over their heads, drops of dew
        Mushroom(new Vector3(-8, 0, 8), 5.5f);
        Mushroom(new Vector3(-10.5f, 0, 5), 3f);
        Mushroom(new Vector3(-6.5f, 0, 5.5f), 1.4f);
        Mushroom(new Vector3(10, 0, -5), 7f);
        Mushroom(new Vector3(7.5f, 0, -2), 2.2f);
        foreach (var (at, size) in new[]
        {
            (new Vector3(8, 0, 11), 11f), (new Vector3(11.5f, 0, 7), 14f), (new Vector3(-11, 0, -8), 13f), (new Vector3(-7, 0, -12), 9f),
        })
            _kit.Place(this, "flower", at, _random.RandfRange(0, Mathf.Tau), size);
        Scatter("dewdrop", 22, 3f, 18f, 0.25f, 0.8f);

        Atmosphere.Magic(this, new Vector3(0, 3.5f, 0), new Vector3(16, 3.5f, 24), 130);
        Atmosphere.Mist(this, new Vector3(0, 0.8f, -4), new Vector3(24, 0.4f, 24), 40);
        AddChild(new OmniLight3D
        {
            Position = TreeAt + new Vector3(0, 5f, 16f),
            LightColor = new Color("FFD36B"), LightEnergy = 2f, OmniRange = 18f,
        });
    }

    private void Mushroom(Vector3 at, float size) =>
        ForestKit.Solidify(_kit.Place(this, "mushroom", at, _random.RandfRange(0, Mathf.Tau), size));

    private void Ring(string model, int index, int count, float near, float far, float small, float big)
    {
        float angle = Mathf.Tau * index / count + _random.RandfRange(-0.1f, 0.1f);
        _kit.Place(this, model, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * _random.RandfRange(near, far),
            _random.RandfRange(0, Mathf.Tau), _random.RandfRange(small, big));
    }

    /// <summary>Scatters between two distances from the path's centre line, clear of the tree's foot.</summary>
    private void Scatter(string model, int count, float near, float far, float small, float big,
        float height = 0, bool solid = false)
    {
        for (int i = 0; i < count; i++)
        {
            float x = _random.RandfRange(near, far) * (_random.Randf() < 0.5f ? -1 : 1);
            var at = new Vector3(Mathf.Clamp(x, -Radius, Radius), height, _random.RandfRange(-Radius, Radius));
            if (new Vector2(at.X - TreeAt.X, at.Z - TreeAt.Z).Length() < 17f) continue;
            var node = _kit.Place(this, model, at, _random.RandfRange(0, Mathf.Tau), _random.RandfRange(small, big));
            if (solid) ForestKit.Solidify(node);
        }
    }
}
