using System.Collections.Generic;
using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Shared base of the cel-shaded fairies: loads a rigged model, gives every surface the toon shader
/// (with an outline pass), and poses bones in code. Subclasses describe a pose each frame with Turn
/// and Shift, in the skeleton's own space (Y up, facing -Z), applied as if each bone's parent were
/// at rest, so the children follow their parents naturally; Apply then sets the bones.
/// </summary>
public abstract partial class ToonFairyModel : Node3D
{
    protected abstract string ModelPath { get; }
    /// <summary>Scale that brings the model to the size the game expects (about 1.8 tall).</summary>
    protected abstract float ModelScale { get; }

    /// <summary>The fairy this model belongs to, and the roster (for the other fairies and the game).</summary>
    protected FairyCharacter Me { get; private set; }
    protected FairyRoster Roster { get; private set; }
    protected Skeleton3D Skeleton { get; private set; }

    private readonly Dictionary<string, int> _bones = new();
    private readonly Dictionary<int, Quaternion> _turn = new();
    private readonly Dictionary<int, Vector3> _shift = new();

    public override void _Ready()
    {
        var model = GD.Load<PackedScene>(ModelPath).Instantiate<Node3D>();
        model.Scale = Vector3.One * ModelScale;
        AddChild(model);
        Skeleton = FindSkeleton(model);
        for (int i = 0; i < Skeleton.GetBoneCount(); i++) _bones[Skeleton.GetBoneName(i)] = i;
        // The glTF importer renames a bone that shares its name with a mesh ("Body" becomes "Body_2"):
        // answer to the original name too, or the pose would silently skip that bone
        for (int i = 0; i < Skeleton.GetBoneCount(); i++)
        {
            string name = Skeleton.GetBoneName(i);
            int cut = name.LastIndexOf('_');
            if (cut > 0 && int.TryParse(name[(cut + 1)..], out _) && !_bones.ContainsKey(name[..cut]))
                _bones[name[..cut]] = i;
        }
        Dress(model);
        for (Node n = GetParent(); n != null; n = n.GetParent())
        {
            if (n is FairyCharacter f) Me ??= f;
            if (n is FairyRoster r) { Roster = r; break; }
        }
    }

    /// <summary>Called every frame with what the fairy is doing, as observed from her motion.</summary>
    public abstract void Animate(float dt, bool airborne, float speed);

    /// <summary>Stands at ease, outside the game (the lobby's stage).</summary>
    public abstract void Idle(float dt);

    /// <summary>
    /// 0 in bloom, 1 dried up: no color or light of her own and her head hanging, as the lobby shows a fairy
    /// nobody has chosen.
    /// </summary>
    public float Withered
    {
        get => _withered;
        set
        {
            if (Mathf.IsEqualApprox(value, _withered)) return;
            _withered = value;
            foreach (var list in _materials.Values)
                foreach (var m in list)
                {
                    m.SetShaderParameter("withered", value);
                    if (m.NextPass is not ShaderMaterial line) continue;
                    if (!_lines.TryGetValue(line, out var ink)) _lines[line] = ink = line.GetShaderParameter("color").AsVector3();
                    line.SetShaderParameter("color", ink.Lerp(DriedLine, value));
                }
            foreach (var (material, color) in _selfLit) material.AlbedoColor = color.Lerp(DriedLight, value);
        }
    }
    private float _withered;
    private readonly List<(StandardMaterial3D Material, Color Color)> _selfLit = new();
    private readonly Dictionary<ShaderMaterial, Vector3> _lines = new(); // outlines and their own color
    private static readonly Vector3 DriedLine = new(0.03f, 0.028f, 0.03f);
    private static readonly Color DriedLight = new("5a5148");

    private static Skeleton3D FindSkeleton(Node n)
    {
        if (n is Skeleton3D s) return s;
        foreach (var c in n.GetChildren())
            if (FindSkeleton(c) is { } found) return found;
        return null;
    }

    // ---------------------------------------------------------------- pose helpers

    /// <summary>Starts a new frame's pose: every bone back to rest unless turned or shifted again.</summary>
    protected void BeginPose()
    {
        _turn.Clear();
        _shift.Clear();
    }

    protected void Turn(string bone, Quaternion q)
    {
        if (_bones.TryGetValue(bone, out int i)) _turn[i] = q;
    }

    /// <summary>Moves a bone by an offset in game units (the model's scale is taken care of).</summary>
    protected void Shift(string bone, Vector3 offset)
    {
        if (_bones.TryGetValue(bone, out int i)) _shift[i] = offset;
    }

    /// <summary>An arm pose: forward (around X: down, front, up), out (away from the body), elbow bend.</summary>
    protected readonly record struct ArmPose(float Forward, float Out, float Elbow)
    {
        public ArmPose Lerp(ArmPose to, float t) => new(
            Mathf.Lerp(Forward, to.Forward, t), Mathf.Lerp(Out, to.Out, t), Mathf.Lerp(Elbow, to.Elbow, t));
    }

    /// <summary>Poses UpperArm_side and ForeArm_side; sign is +1 for the right arm (+X), -1 for the left.</summary>
    protected void PoseArm(string side, float sign, ArmPose p)
    {
        Turn($"UpperArm_{side}", new Quaternion(Vector3.Right, p.Forward) * new Quaternion(Vector3.Back, sign * p.Out));
        Turn($"ForeArm_{side}", new Quaternion(Vector3.Right, p.Elbow));
    }

    protected static void Ease(ref float value, float target, float rate, float dt) =>
        value = Mathf.MoveToward(value, target, dt * rate);

    /// <summary>Sets every bone from its rest pose plus this frame's skeleton-space turn and shift.</summary>
    protected void Apply()
    {
        if (_withered > 0 && _bones.TryGetValue("Head", out int head))
            _turn[head] = new Quaternion(Vector3.Right, -0.42f * _withered) * _turn.GetValueOrDefault(head, Quaternion.Identity);
        for (int i = 0; i < Skeleton.GetBoneCount(); i++)
        {
            var rest = Skeleton.GetBoneRest(i);
            int parent = Skeleton.GetBoneParent(i);
            var parentRest = parent >= 0 ? Skeleton.GetBoneGlobalRest(parent).Basis.Orthonormalized() : Basis.Identity;
            var toParent = parentRest.Inverse();
            var rotation = rest.Basis.GetRotationQuaternion();
            if (_turn.TryGetValue(i, out var q))
                rotation = (toParent * new Basis(q) * parentRest).GetRotationQuaternion() * rotation;
            var position = rest.Origin;
            if (_shift.TryGetValue(i, out var d)) position += toParent * (d / ModelScale);
            Skeleton.SetBonePoseRotation(i, rotation.Normalized());
            Skeleton.SetBonePosePosition(i, position);
        }
    }

    // ---------------------------------------------------------------- materials

    // Material looks by name: gloss, rim, emission, outline
    private static readonly Dictionary<string, (float Gloss, float Rim, float Glow, bool Line)> Looks = new()
    {
        // shared
        ["Eye"] = (0f, 0f, 0f, false), ["Shine"] = (0f, 0f, 0.4f, false), ["Mouth"] = (0f, 0f, 0f, false),
        ["Brow"] = (0f, 0f, 0f, false),
        // Jaru
        ["Spine"] = (0f, 0.25f, 0f, false), ["Areole"] = (0f, 0.2f, 0f, false), ["Stamen"] = (0f, 0.2f, 0.1f, false),
        ["Stigma"] = (0f, 0.2f, 0.1f, false), ["Fruit"] = (0.25f, 0.35f, 0f, true), ["Brass"] = (0.8f, 0.4f, 0f, true),
        ["NightPetal"] = (0f, 0.3f, 0.18f, true), ["Sepal"] = (0f, 0.3f, 0.05f, true), ["WingDry"] = (0f, 0.5f, 0.25f, true),
        ["WingVein"] = (0f, 0f, 0f, false), ["ChitaWhite"] = (0f, 0.2f, 0f, false),
        // Sumare
        ["Iris"] = (0f, 0f, 0f, false), ["Pupil"] = (0f, 0f, 0f, false), ["Lash"] = (0f, 0f, 0f, false),
        ["Jequiriti"] = (0.8f, 0.3f, 0f, true), ["JequiritiEye"] = (0.5f, 0f, 0f, false),
        ["WingPetal"] = (0f, 0.5f, 0.25f, true),
        // Ipe
        ["SeedWing"] = (0f, 0.5f, 0.25f, true),
        // Irupe
        ["MoonGlow"] = (0f, 0.3f, 0.9f, false), ["MoonIris"] = (0.3f, 0f, 0.35f, false), ["MoonWing"] = (0f, 0.5f, 0.35f, true),
        ["LilyPetal"] = (0f, 0.4f, 0.08f, true), ["MoonFace"] = (0f, 0.2f, 0.35f, true), ["LilyHair"] = (0f, 0.4f, 0.08f, true), ["PadRim"] = (0f, 0.3f, 0f, true),
    };

    // Outline colors for surfaces whose material color is white (painted with vertex colors)
    private static readonly Dictionary<string, Color> Ink = new()
    {
        ["CactusBody"] = new Color("17322a"),
        ["SumareBody"] = new Color("3a2a40"), ["OrchidPetal"] = new Color("6a2a5e"), ["OrchidSepal"] = new Color("6a2a5e"),
        ["OrchidLip"] = new Color("5a1240"), ["AerialRoot"] = new Color("3e5a45"), ["OrchidLeaf"] = new Color("27421f"),
        ["LeafSheath"] = new Color("2f4a24"), ["WingPetal"] = new Color("8a6aa8"), ["Antenna"] = new Color("4a1040"),
        ["Bow"] = new Color("4a1040"),
        ["IpeSkin"] = new Color("4a2e10"), ["TrumpetTube"] = new Color("8a4a08"), ["TrumpetLobe"] = new Color("8a4a08"),
        ["PalmLeaf"] = new Color("27421f"), ["Twig"] = new Color("2e1e14"), ["SeedWing"] = new Color("8a7a5a"),
        ["Seed"] = new Color("3a2a1a"), ["Bud"] = new Color("8a4a08"),
        ["IrupeSkin"] = new Color("6a5a8a"), ["LilyPetal"] = new Color("9a8aa8"), ["LilyHair"] = new Color("8a7aa0"),
        ["LilyInner"] = new Color("8a2a5a"), ["LilySepal"] = new Color("3a0818"), ["MoonFace"] = new Color("6a6a8a"),
        ["PadRim"] = new Color("3a0818"), ["MoonWing"] = new Color("7a8aa8"),
    };

    private static readonly HashSet<string> TranslucentSurfaces = new() { "WingDry", "WingPetal", "SeedWing", "MoonWing" };
    private static readonly HashSet<string> StayWhite = new() { "NightPetal", "Stamen", "Stigma", "IrupeSkin" };
    // Self-lit surfaces: no light bands and no shadows cast on them (a moon is its own light)
    private static readonly HashSet<string> SelfLit = new() { "MoonFace" };
    private static readonly HashSet<string> WarmShadow = new() { "IpeSkin" };   // her face would go grey in shade

    private static readonly Shader Toon = GD.Load<Shader>("res://Assets/Shaders/toon.gdshader");
    private static readonly Shader Translucent = GD.Load<Shader>("res://Assets/Shaders/toon_translucent.gdshader");
    private static readonly Shader Outline = GD.Load<Shader>("res://Assets/Shaders/toon_outline.gdshader");

    private readonly Dictionary<string, List<ShaderMaterial>> _materials = new();

    /// <summary>Sets the glow of every surface made of the named material (e.g. a light that brightens).</summary>
    protected void SetGlow(string material, float emission)
    {
        if (_materials.TryGetValue(material, out var list))
            foreach (var m in list) m.SetShaderParameter("emission", emission);
    }

    private void Dress(Node n)
    {
        if (n is MeshInstance3D mesh)
        {
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                var source = mesh.Mesh.SurfaceGetMaterial(i);
                var color = source is BaseMaterial3D b ? b.AlbedoColor : Colors.White;
                string name = source?.ResourceName ?? "";
                if (SelfLit.Contains(name))
                {
                    var lit = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
                        AlbedoColor = color, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    };
                    mesh.SetSurfaceOverrideMaterial(i, lit);
                    _selfLit.Add((lit, color));
                    continue;
                }
                var material = ToonMaterial(color, name);
                mesh.SetSurfaceOverrideMaterial(i, material);
                if (!_materials.TryGetValue(name, out var list)) _materials[name] = list = new();
                list.Add(material);
            }
        }
        foreach (var c in n.GetChildren()) Dress(c);
    }

    private static ShaderMaterial ToonMaterial(Color color, string name)
    {
        var look = Looks.TryGetValue(name, out var l) ? l : (0f, 0.35f, 0f, true);
        var m = new ShaderMaterial { Shader = TranslucentSurfaces.Contains(name) ? Translucent : Toon };
        m.SetShaderParameter("albedo", new Vector3(color.R, color.G, color.B));
        m.SetShaderParameter("gloss", look.Item1);
        m.SetShaderParameter("rim_strength", look.Item2);
        m.SetShaderParameter("emission", look.Item3);
        if (StayWhite.Contains(name))
            m.SetShaderParameter("shadow_tint", new Vector3(0.8f, 0.78f, 0.84f)); // white petals stay white in shade
        else if (WarmShadow.Contains(name))
            m.SetShaderParameter("shadow_tint", new Vector3(0.95f, 0.8f, 0.74f));
        if (look.Item4)
        {
            Color ink;
            if (Ink.TryGetValue(name, out var c)) ink = c;
            else
            {
                var dark = color.Darkened(0.72f);
                ink = new Color(dark.R * 0.85f, dark.G * 0.85f, dark.B * 1.1f + 0.03f);
            }
            var line = new ShaderMaterial { Shader = Outline };
            line.SetShaderParameter("color", new Vector3(ink.R, ink.G, ink.B));
            m.NextPass = line;
        }
        return m;
    }
}
