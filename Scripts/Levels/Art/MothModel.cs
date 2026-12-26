using System.Collections.Generic;
using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// The cel-shaded moths (tools/art/make_moths.py), posed in code: the witch moth that hunts Irupe's light,
/// and the gentle hawkmoth that drinks from the mandacaru's flower. Purely visual; faces -Z.
/// </summary>
public partial class MothModel : Node3D
{
    /// <summary>What it is doing this frame: how fast it flies, whether it hunts a light, whether it drinks.</summary>
    public readonly record struct State(float Speed, bool Hunting, bool Drinking);

    /// <summary>Where the tip of the hawkmoth's tongue is while it drinks, so it can be put on the nectar.</summary>
    public static readonly Vector3 TongueTip = new(0, -0.77f, -0.77f);

    private static readonly Shader Toon = GD.Load<Shader>("res://Assets/Shaders/toon.gdshader");
    private static readonly Shader Outline = GD.Load<Shader>("res://Assets/Shaders/toon_outline.gdshader");

    private readonly bool _gentle;
    private readonly Dictionary<string, Node3D> _parts = new();
    private readonly Dictionary<string, ShaderMaterial> _materials = new();
    private float _time, _beat, _hunt, _drink, _pace;

    public MothModel() : this(false) { }

    public MothModel(bool gentle) => _gentle = gentle;

    public override void _Ready()
    {
        var model = GD.Load<PackedScene>($"res://Assets/Models/{(_gentle ? "hawk" : "witch")}_moth.glb").Instantiate<Node3D>();
        AddChild(model);
        Dress(model);
        Pose(0, default);
    }

    /// <summary>Moves it on by dt, easing from what it was doing before.</summary>
    public void Pose(float dt, State s)
    {
        _time += dt;
        _hunt = Mathf.MoveToward(_hunt, s.Hunting ? 1 : 0, dt * 3);
        _drink = Mathf.MoveToward(_drink, s.Drinking ? 1 : 0, dt * 3);
        _pace = Mathf.MoveToward(_pace, Mathf.Clamp(s.Speed / 2.5f, 0, 1), dt * 3);

        // The witch rows the air with slow, deep strokes, faster on the hunt; the hawkmoth hovers on a quick, shallow beat
        float rate = _gentle ? 22 + 6 * _pace : 7 + 4 * _pace + 8 * _hunt;
        _beat += dt * rate;
        float stroke = Mathf.Sin(_beat), late = Mathf.Sin(_beat - 0.7f);
        float reach = _gentle ? 0.5f : 0.62f;
        float lift = _gentle ? 0.12f : 0.2f;
        foreach (float side in new[] { 1f, -1f })
        {
            string at = side > 0 ? "R" : "L";
            // On the hunt the wings sweep forward and show their eyespots
            Turn($"Fore_{at}", new Vector3(0.18f * Mathf.Cos(_beat), side * 0.14f * _hunt, side * (lift + reach * stroke)));
            Turn($"Hind_{at}", new Vector3(0.12f * Mathf.Cos(_beat - 0.7f), 0, side * (lift * 0.4f + reach * 0.8f * late)));
            float feel = Mathf.Sin(_time * 1.7f + side) * 0.07f;
            Turn($"Antenna_{at}", new Vector3(feel - 0.25f * _hunt, side * (feel * 0.6f + 0.2f * _hunt), 0));
        }
        // It flies with its chest up, so its wings show from the front, and lies flatter as it speeds up
        float pitch = Mathf.Lerp(Mathf.Lerp(0.6f, 0.4f, _pace), 0.75f, _hunt) * (1 - _drink) + 0.05f * Mathf.Sin(_time * 1.3f);
        if (_gentle) pitch *= 0.7f;
        Rotation = new Vector3(pitch * (1 - _drink), Rotation.Y, Rotation.Z);
        Turn("Abdomen", new Vector3(0.22f * pitch + 0.06f * late, 0.05f * Mathf.Sin(_time * 0.9f), 0));
        Turn("Legs", new Vector3(-0.3f * _pace + 0.08f * Mathf.Sin(_time * 2.1f), 0, 0));
        if (_parts.TryGetValue("TongueCoiled", out var coiled) && _parts.TryGetValue("TongueOut", out var tongue))
        {
            coiled.Visible = _drink < 0.4f;
            tongue.Visible = !coiled.Visible;
            tongue.Scale = Vector3.One * Mathf.Max(0.1f, (_drink - 0.4f) / 0.6f);
        }
        if (_materials.TryGetValue("MothEye", out var eye)) eye.SetShaderParameter("emission", 0.35f + 0.6f * _hunt);
        if (!_gentle && _materials.TryGetValue("MothWing", out var wing)) wing.SetShaderParameter("emission", 0.3f + 0.5f * _hunt);
    }

    /// <summary>How far the body rides up and down with each stroke.</summary>
    public float Bob => (_gentle ? -0.02f : -0.07f) * Mathf.Sin(_beat - 0.4f) + 0.06f * Mathf.Sin(_time * 1.1f) * (1 - _drink);

    private void Turn(string part, Vector3 euler)
    {
        if (_parts.TryGetValue(part, out var node)) node.Rotation = euler;
    }

    private void Dress(Node n)
    {
        if (n is Node3D part) _parts[n.Name] = part;
        if (n is MeshInstance3D { Mesh: { } mesh } instance)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                instance.SetSurfaceOverrideMaterial(i, Paint(mesh.SurfaceGetMaterial(i)?.ResourceName ?? ""));
        foreach (var child in n.GetChildren()) Dress(child);
    }

    /// <summary>One toon material per surface name; the colors themselves are painted in the model's vertices.</summary>
    private ShaderMaterial Paint(string name)
    {
        if (_materials.TryGetValue(name, out var made)) return made;
        bool eye = name is "MothEye" or "MothSoftEye";
        var m = new ShaderMaterial { Shader = Toon };
        m.SetShaderParameter("albedo", Vector3.One * (_gentle ? 0.8f : 1f));   // sand would burn out in her light
        m.SetShaderParameter("gloss", eye ? 0.6f : 0f);
        m.SetShaderParameter("rim_strength", eye ? 0f : 0.4f);
        m.SetShaderParameter("emission", _gentle ? 0.04f : 0.3f);
        var ink = new Color(_gentle ? "3A2618" : "120818").SrgbToLinear();
        var line = new ShaderMaterial { Shader = Outline };
        line.SetShaderParameter("color", new Vector3(ink.R, ink.G, ink.B));
        line.SetShaderParameter("width", 1.6f);
        m.NextPass = line;
        return _materials[name] = m;
    }
}
