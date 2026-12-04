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
    private static readonly Dictionary<string, (string Dying, string Restored)> Palette = new()
    {
        ["Ground"] = ("7A5C40", "4F8A45"),
        ["Bark"] = ("46332B", "6B4530"),
        ["Foliage"] = ("9A7B3F", "3FA356"),
        ["Rock"] = ("6E6A66", "7C8378"),
        ["Cactus"] = ("56704A", "4C8F4E"),
        ["Petal"] = ("BFB6A6", "FFF6E8"),
        ["Cap"] = ("8A4B34", "D2553C"),
        ["Stem"] = ("BCAE92", "F0E2C0"),
        ["Moss"] = ("6B6334", "5E9A3E"),
        ["Blossom"] = ("B79AA8", "FFB8E0"),
        ["Dew"] = ("8FB4D0", "CFF4FF"),
    };

    private readonly Dictionary<string, StandardMaterial3D> _materials = new();
    private readonly Dictionary<string, PackedScene> _models = new();

    public ForestKit()
    {
        foreach (var (name, colors) in Palette)
            _materials[name] = new StandardMaterial3D
            {
                AlbedoColor = new Color(colors.Dying),
                Roughness = 0.95f,
                // Grass blades are single triangles, seen from both sides
                CullMode = name == "Foliage" ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back,
            };

        // Dew is a lens of water: see-through, glossy and faintly lit from inside
        var dew = _materials["Dew"];
        dew.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        dew.AlbedoColor = new Color(dew.AlbedoColor, 0.4f);
        dew.Roughness = 0.05f;
        dew.EmissionEnabled = true;
        dew.Emission = new Color("6FAFD0");
        dew.EmissionEnergyMultiplier = 0.35f;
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
        Paint(node);
        return node;
    }

    public void Bloom(Node owner, double seconds)
    {
        var tween = owner.CreateTween().SetParallel();
        foreach (var (name, material) in _materials)
            tween.TweenProperty(material, "albedo_color",
                new Color(new Color(Palette[name].Restored), material.AlbedoColor.A), seconds); // dew stays clear
    }

    private void Paint(Node node)
    {
        if (node is MeshInstance3D { Mesh: { } mesh } instance)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                if (_materials.TryGetValue(mesh.SurfaceGetMaterial(i)?.ResourceName ?? "", out var material))
                    instance.SetSurfaceOverrideMaterial(i, material);
        foreach (var child in node.GetChildren()) Paint(child);
    }
}
