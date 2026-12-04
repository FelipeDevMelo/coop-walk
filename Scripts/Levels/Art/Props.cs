using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>Places the Blender-made game objects (their colors come with the model).</summary>
public static class Props
{
    public static Node3D Place(Node parent, string model, Vector3 position, Vector3 scale, float yaw = 0)
    {
        var node = GD.Load<PackedScene>($"res://Assets/Models/{model}.glb").Instantiate<Node3D>();
        node.Position = position;
        node.Rotation = new Vector3(0, yaw, 0);
        node.Scale = scale;
        parent.AddChild(node);
        return node;
    }

    /// <summary>A rough surface for walls and blocks: color broken up by noise, no UVs needed.</summary>
    public static StandardMaterial3D Rough(Color color, float grain = 0.12f)
    {
        var shades = new Gradient
        {
            Offsets = new[] { 0f, 1f },
            Colors = new[] { new Color(0.68f, 0.68f, 0.68f), Colors.White },
        };
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            AlbedoTexture = new NoiseTexture2D
            {
                Noise = new FastNoiseLite { Frequency = 0.018f, Seed = 5 },
                Seamless = true,
                ColorRamp = shades,
            },
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = Vector3.One * grain,
            Roughness = 1f,
        };
    }
}
