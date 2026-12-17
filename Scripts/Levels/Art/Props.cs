using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// Places the Blender-made game objects (tools/art/make_kit.py). Their colors come with the model; they are
/// cel-shaded like the fairies, outlined so the things players use stand out from the scenery.
/// </summary>
public static class Props
{
    public static Node3D Place(Node parent, string model, Vector3 position, Vector3 scale, float yaw = 0)
    {
        var node = GD.Load<PackedScene>($"res://Assets/Models/{model}.glb").Instantiate<Node3D>();
        node.Position = position;
        node.Rotation = new Vector3(0, yaw, 0);
        node.Scale = scale;
        Dress(node);
        parent.AddChild(node);
        return node;
    }

    private static readonly Shader Toon = GD.Load<Shader>("res://Assets/Shaders/toon.gdshader");
    private static readonly Shader Outline = GD.Load<Shader>("res://Assets/Shaders/toon_outline.gdshader");
    private static readonly System.Collections.Generic.Dictionary<Color, ShaderMaterial> Made = new();

    private static void Dress(Node n)
    {
        if (n is MeshInstance3D { Mesh: { } mesh } instance)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                if (mesh.SurfaceGetMaterial(i) is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } source)
                    instance.SetSurfaceOverrideMaterial(i, ToonFor(source.AlbedoColor));
        foreach (var child in n.GetChildren()) Dress(child);
    }

    /// <summary>One shared toon material per color: the model's color, an outline in a dark, cool version of it.</summary>
    private static ShaderMaterial ToonFor(Color color)
    {
        if (Made.TryGetValue(color, out var made)) return made;
        var l = color.SrgbToLinear();
        var m = new ShaderMaterial { Shader = Toon };
        m.SetShaderParameter("albedo", new Vector3(l.R, l.G, l.B));
        m.SetShaderParameter("rim_strength", 0.25f);
        var ink = color.Darkened(0.7f).SrgbToLinear();
        var line = new ShaderMaterial { Shader = Outline };
        line.SetShaderParameter("color", new Vector3(ink.R * 0.85f, ink.G * 0.85f, ink.B * 1.05f + 0.01f));
        line.SetShaderParameter("width", 2.2f);
        m.NextPass = line;
        return Made[color] = m;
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
