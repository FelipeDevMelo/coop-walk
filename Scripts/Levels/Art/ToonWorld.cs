using System.Collections.Generic;
using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// Gives the code-built scenery (terrain, the colossus, ledges, doors, puzzle pieces) the world's cel
/// shading. When a level has been built, every plain opaque StandardMaterial3D under it is swapped for a
/// toon material with the forest kit's world settings. The swap keeps a live link: code that changes the
/// original material afterwards (a tween that makes the area bloom, a plate that lights up) still works,
/// because the toon copy follows its color and glow every frame. Transparent and unshaded materials
/// (mist, beacons, ghostly platforms) are left alone, and so are models that are already toon.
/// </summary>
public partial class ToonWorld : Node
{
    private static readonly Shader Toon = GD.Load<Shader>("res://Assets/Shaders/toon.gdshader");

    private readonly Dictionary<StandardMaterial3D, ShaderMaterial> _made = new();
    private readonly List<(StandardMaterial3D Source, ShaderMaterial Toon)> _links = new();
    private readonly Dictionary<StandardMaterial3D, (Color Albedo, bool Glows, Color Emission, float Energy)> _seen = new();

    /// <summary>Converts everything under the level once it is built, and keeps the copies in step.</summary>
    public static void Apply(Node level)
    {
        var world = new ToonWorld { Name = "ToonWorld" };
        level.AddChild(world);
        world.Convert(level);
        GD.Print($"Toon world: {world._links.Count} materials");
    }

    private void Convert(Node n)
    {
        if (n is GeometryInstance3D geometry && n is not CpuParticles3D && n is not GpuParticles3D)
        {
            if (geometry.MaterialOverride is StandardMaterial3D over && Copy(over) is { } toonOver)
                geometry.MaterialOverride = toonOver;
            if (n is MeshInstance3D { Mesh: { } mesh } instance)
                for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                {
                    var source = instance.GetSurfaceOverrideMaterial(i) ?? mesh.SurfaceGetMaterial(i);
                    if (source is StandardMaterial3D standard && Copy(standard) is { } toon)
                        instance.SetSurfaceOverrideMaterial(i, toon);
                }
        }
        foreach (var child in n.GetChildren()) Convert(child);
    }

    private const string RestoredMeta = "restored";

    /// <summary>The color a material takes inside a healed zone. Set it before the level finishes building.</summary>
    public static void SetRestored(StandardMaterial3D source, Color color) => source.SetMeta(RestoredMeta, color);

    private ShaderMaterial Copy(StandardMaterial3D source)
    {
        if (_made.TryGetValue(source, out var made)) return made;
        if (source.Transparency != BaseMaterial3D.TransparencyEnum.Disabled ||
            source.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded || source.AlbedoColor.A < 0.99f)
            return null;
        var m = new ShaderMaterial { Shader = Toon };
        // The world's settings, as in ForestKit: softer half-lit band under the low sun, soft shadow edges
        m.SetShaderParameter("rim_strength", 0.12f);
        m.SetShaderParameter("mid_tone", 0.55f);
        m.SetShaderParameter("full_at", 0.62f);
        m.SetShaderParameter("soft_shadows", 1.0f);
        m.SetShaderParameter("shadow_fill", 0.18f);
        m.SetShaderParameter("use_vertex_color", source.VertexColorUseAsAlbedo ? 1f : 0f);
        if (source.HasMeta(RestoredMeta)) HealingZone.Paint(m, source.GetMeta(RestoredMeta).AsColor());
        if (source.CullMode == BaseMaterial3D.CullModeEnum.Disabled) m.RenderPriority = 0;
        _made[source] = m;
        _links.Add((source, m));
        Sync(source, m);
        return m;
    }

    public override void _Process(double delta)
    {
        foreach (var (source, toon) in _links) Sync(source, toon);
    }

    private void Sync(StandardMaterial3D source, ShaderMaterial toon)
    {
        var state = (source.AlbedoColor, source.EmissionEnabled, source.Emission, source.EmissionEnergyMultiplier);
        if (_seen.TryGetValue(source, out var was) && was == state) return;
        _seen[source] = state;
        var c = source.AlbedoColor.SrgbToLinear();
        toon.SetShaderParameter("albedo", new Vector3(c.R, c.G, c.B));
        var glow = source.EmissionEnabled ? source.Emission.SrgbToLinear() * source.EmissionEnergyMultiplier : Colors.Black;
        toon.SetShaderParameter("glow", new Vector3(glow.R, glow.G, glow.B));
    }
}
