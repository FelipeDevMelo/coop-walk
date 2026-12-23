using Godot;
using System.Collections.Generic;

namespace CoopWalk.Levels.Art;

/// <summary>
/// Places the Blender-made models of one area and paints them with a shared palette, matched by
/// material name, so the whole area can bloom by tweening a few materials. Visuals only: levels add
/// their own collision. Colors come from docs/ART.md.
/// </summary>
public class ForestKit
{
    private static readonly Dictionary<string, (string Dying, string Restored)> Defaults = new()
    {
        ["Ground"] = ("7A5C40", "4F8A45"),
        ["Bark"] = ("46332B", "6B4530"),
        ["Foliage"] = ("9A7B3F", "3FA356"),
        ["Rock"] = ("6E6A66", "7C8378"),
        ["Cactus"] = ("56704A", "4C8F4E"),
        ["Petal"] = ("BFB6A6", "FFF6E8"),
        ["Cap"] = ("8A4B34", "D2553C"),
        ["Gills"] = ("8F7A5C", "EED8B4"),
        ["Path"] = ("7A5C40", "8A6A48"),
        ["Heart"] = ("C99A3E", "FFD36B"),
        ["Leaf"] = ("8F6A34", "B98A3E"),
        ["Spine"] = ("BCAE92", "F4ECD8"),
        ["Seedhead"] = ("A8915E", "E8D7A0"),
        ["Stem"] = ("BCAE92", "F0E2C0"),
        ["Moss"] = ("6B6334", "5E9A3E"),
        ["Blossom"] = ("B79AA8", "FFB8E0"),
        ["Dew"] = ("8FB4D0", "CFF4FF"),
    };

    private readonly Dictionary<string, (string Dying, string Restored)> Palette = new(Defaults);
    // Cel-shaded like the fairies: material color (from the palette) times the model's painted vertex
    // colors. Models already redone for the toon style also get an outline, from their own copy.
    private readonly Dictionary<string, ShaderMaterial> _materials = new(), _outlined = new();
    private readonly StandardMaterial3D _dew;
    private readonly StandardMaterial3D _bare; // what tree canopies are painted with when they are left out
    private readonly Dictionary<string, PackedScene> _models = new();

    /// <summary>Models rebuilt for the cel-shaded style (smooth, painted, outlined); the rest are the first low-poly pass.</summary>
    private static readonly HashSet<string> Redone = new()
    {
        "mushroom", "grass_tuft", "blade_clump", "ground_square", "flower", "fallen_leaf", "moss", "dewdrop", "rock",
        "dead_tree", "colossus", "mother_tree", "mandacaru", "cliff", "ground",
    };

    private static readonly Shader Toon = GD.Load<Shader>("res://Assets/Shaders/toon.gdshader");
    private static readonly Shader ToonDouble = GD.Load<Shader>("res://Assets/Shaders/toon_double.gdshader");
    private static readonly Shader Outline = GD.Load<Shader>("res://Assets/Shaders/toon_outline.gdshader");

    /// <param name="overrides">Colors that replace the shared ones, by material name.</param>
    /// <param name="bareTrees">Dead trees are placed without their canopies, just branches.</param>
    public ForestKit(Dictionary<string, (string, string)> overrides = null, bool bareTrees = false)
    {
        foreach (var (name, colors) in overrides ?? new()) Palette[name] = colors;
        if (bareTrees)
            _bare = new StandardMaterial3D
            {
                AlbedoColor = new Color(0, 0, 0, 0),
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            };

        foreach (var (name, colors) in Palette)
        {
            if (name == "Dew") continue;
            _materials[name] = ToonMaterial(name, new Color(colors.Dying), false);
            _outlined[name] = ToonMaterial(name, new Color(colors.Dying), true);
            foreach (var m in new[] { _materials[name], _outlined[name] }) HealingZone.Paint(m, new Color(colors.Restored));
        }

        // Dew is a lens of water: see-through, glossy and faintly lit from inside
        _dew = new StandardMaterial3D
        {
            AlbedoColor = new Color(new Color(Palette["Dew"].Dying), 0.4f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.05f,
            EmissionEnabled = true,
            Emission = new Color("6FAFD0"),
            EmissionEnergyMultiplier = 0.35f,
        };
    }

    private static ShaderMaterial ToonMaterial(string name, Color color, bool outlined)
    {
        // Grass blades and leaves are single sheets, seen from both sides
        bool thin = name is "Foliage" or "Leaf";
        var m = new ShaderMaterial { Shader = thin ? ToonDouble : Toon };
        SetAlbedo(m, color);
        // The world sits back behind the characters: darker half-lit band, less glow in the shade
        m.SetShaderParameter("rim_strength", 0.15f);
        m.SetShaderParameter("mid_tone", 0.55f);
        m.SetShaderParameter("full_at", 0.62f);   // under the low sun flat ground stays in the half-lit band
        m.SetShaderParameter("soft_shadows", 1.0f);
        m.SetShaderParameter("shadow_fill", 0.18f);
        // Grass and the floor get no outline: lines on every blade and along the ground would be noise
        if (outlined && !thin && name is not ("Ground" or "Path" or "Seedhead" or "Spine"))
        {
            var line = new ShaderMaterial { Shader = Outline };
            line.SetShaderParameter("width", 2.0f);
            m.NextPass = line;
            SetAlbedo(m, color);
        }
        return m;
    }

    /// <summary>The surface color, and for an outlined one a line in a dark, cool version of it.</summary>
    private static void SetAlbedo(ShaderMaterial m, Color c)
    {
        // A vec3 uniform takes the numbers as they are: palette colors are sRGB, the shader works in linear
        var l = c.SrgbToLinear();
        m.SetShaderParameter("albedo", new Vector3(l.R, l.G, l.B));
        if (m.NextPass is ShaderMaterial line)
        {
            var dark = c.Darkened(0.7f).SrgbToLinear();
            line.SetShaderParameter("color", new Vector3(dark.R * 0.85f, dark.G * 0.85f, dark.B * 1.05f + 0.01f));
        }
    }

    /// <summary>Gives a placed model collision that follows its shape (roots, caps and boulders to climb).</summary>
    public static void Solidify(Node node)
    {
        if (node is MeshInstance3D mesh) mesh.CreateTrimeshCollision();
        foreach (var child in node.GetChildren())
            if (child is not StaticBody3D) Solidify(child);
    }

    public Node3D Place(Node parent, string model, Vector3 position, float yaw = 0, float scale = 1)
    {
        if (!_models.TryGetValue(model, out var scene))
            _models[model] = scene = GD.Load<PackedScene>($"res://Assets/Models/{model}.glb");
        var node = scene.Instantiate<Node3D>();
        node.Position = position;
        node.Rotation = new Vector3(0, yaw, 0);
        node.Scale = Vector3.One * scale;
        parent.AddChild(node);
        Paint(node, model == "dead_tree", Redone.Contains(model));
        return node;
    }

    public void Bloom(Node owner, double seconds)
    {
        var tween = owner.CreateTween().SetParallel();
        foreach (var set in new[] { _materials, _outlined })
            foreach (var (name, material) in set)
            {
                var m = material;
                tween.TweenMethod(Callable.From<Color>(c => SetAlbedo(m, c)),
                    new Color(Palette[name].Dying), new Color(Palette[name].Restored), seconds);
            }
        tween.TweenProperty(_dew, "albedo_color", new Color(new Color(Palette["Dew"].Restored), _dew.AlbedoColor.A), seconds);
    }

    private void Paint(Node node, bool tree, bool redone)
    {
        var set = redone ? _outlined : _materials;
        if (node is MeshInstance3D { Mesh: { } mesh } instance)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                string name = mesh.SurfaceGetMaterial(i)?.ResourceName ?? "";
                if (tree && _bare != null && name == "Foliage") instance.SetSurfaceOverrideMaterial(i, _bare);
                else if (name == "Dew") instance.SetSurfaceOverrideMaterial(i, _dew);
                else if (set.TryGetValue(name, out var material)) instance.SetSurfaceOverrideMaterial(i, material);
            }
        foreach (var child in node.GetChildren()) Paint(child, tree, redone);
    }
}
