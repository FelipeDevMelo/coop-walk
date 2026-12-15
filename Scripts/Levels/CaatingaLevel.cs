using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels;

/// <summary>
/// The Caatinga scene with the art kit applied over its blocks: rough rock and earth surfaces,
/// cactus, boulders and dry grass. Collision and puzzle elements stay as placed in the editor.
/// </summary>
public partial class CaatingaLevel : Level
{
    private readonly ForestKit _kit = new();

    public override bool IsInCaatinga(Vector3 position) => true;

    public override void _Ready()
    {
        base._Ready();
        PaintBlocks(GetNode("Geometry"));
        ReplaceDecor();
        Dress();
    }

    public override void Restore()
    {
        base.Restore();
        _kit.Bloom(this, 3.0);
    }

    /// <summary>The blocks share a few materials; roughening those textures every wall at once.</summary>
    private static void PaintBlocks(Node geometry)
    {
        foreach (var node in geometry.GetChildren())
        {
            if (node is not CsgBox3D { Material: StandardMaterial3D material } || material.AlbedoTexture != null) continue;
            var rough = Props.Rough(material.AlbedoColor, 0.09f);
            material.AlbedoTexture = rough.AlbedoTexture;
            material.Uv1Triplanar = material.Uv1WorldTriplanar = true;
            material.Uv1Scale = rough.Uv1Scale;
            material.Roughness = 1f;
        }
    }

    private void ReplaceDecor()
    {
        foreach (var node in GetNode("Decor").GetChildren())
        {
            if (node is not CsgShape3D shape) continue;
            shape.Visible = false;
            bool cactus = shape is CsgCylinder3D;
            var floor = shape.Position - new Vector3(0, cactus ? 1.3f : 0.5f, 0);
            _kit.Place(this, cactus ? "mandacaru" : "rock", floor, shape.Position.Z, cactus ? 1.9f : 1.6f); // towers and boulders to a fairy
        }
    }

    private void Dress()
    {
        // A fixed seed: every peer builds the same canyon
        var random = new RandomNumberGenerator { Seed = 23 };
        Tufts(random, 0f, -32f, 10f, 120);
        Tufts(random, 3.5f, -79f, -53f, 90);
        Litter(random, 0f, -31f, 9f, 16);
        Litter(random, 3.5f, -78f, -54f, 12);

        // The canyon walls shade the low sun: warm bounce light keeps the puzzles readable
        for (float z = 2f; z > -80f; z -= 13f)
            AddChild(new OmniLight3D
            {
                Position = new Vector3(0, 11f, z),
                LightColor = new Color("FFD2A0"),
                LightEnergy = 1.3f,
                OmniRange = 19f,
                OmniAttenuation = 0.7f,
            });

        foreach (float side in new[] { -1f, 1f })
        {
            // Pebbles along the foot of the walls, low enough to walk through
            for (float z = 9f; z > -32f; z -= 2.6f)
                _kit.Place(this, "rock", new Vector3(side * 7.8f, -0.05f, z + random.RandfRange(-1f, 1f)),
                    random.RandfRange(0, Mathf.Tau), random.RandfRange(0.5f, 1f));
            // Dry grass like cane along the walls, left out around the jars so they stay in sight
            for (float z = 8f; z > -31f; z -= 3.4f)
                if (z > -4f || z < -15f)
                    _kit.Place(this, "blade_clump", new Vector3(side * 8f, 0, z + random.RandfRange(-1f, 1f)),
                        random.RandfRange(0, Mathf.Tau), random.RandfRange(2f, 3.6f));
            // Boulders jutting from the cliffs, well above anything the puzzles use
            for (float z = 8f; z > -80f; z -= 4.5f)
                _kit.Place(this, "rock", new Vector3(side * 8.7f, random.RandfRange(13.5f, 19.5f), z),
                    random.RandfRange(0, Mathf.Tau), random.RandfRange(1.2f, 2.2f));
        }
    }

    /// <summary>Fallen leaves as big as a courtyard, flat on the ground.</summary>
    private void Litter(RandomNumberGenerator random, float height, float from, float to, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var at = new Vector3(random.RandfRange(-6.5f, 6.5f), height + 0.02f, random.RandfRange(from, to));
            _kit.Place(this, "fallen_leaf", at, random.RandfRange(0, Mathf.Tau), random.RandfRange(1.5f, 3.5f));
        }
    }

    private void Tufts(RandomNumberGenerator random, float height, float from, float to, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var at = new Vector3(random.RandfRange(-7.6f, 7.6f), height, random.RandfRange(from, to));
            _kit.Place(this, "grass_tuft", at, random.RandfRange(0, Mathf.Tau), random.RandfRange(0.5f, 1.1f));
        }
    }
}
