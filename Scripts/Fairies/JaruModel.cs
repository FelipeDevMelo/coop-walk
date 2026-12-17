using System.Collections.Generic;
using CoopWalk.Core;
using CoopWalk.Magic;
using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Jaru (Heavy) in the cel-shaded style: a rigged model (tools/art/make_jaru.py) whose bones are
/// posed here every frame, so states blend freely: idle, walk, flight, lifting a stone, holding
/// Small over her head, hanging, clinging, a charged wind-up and the two throws.
/// Poses are rotations in the skeleton's own space (Y up, facing -Z) applied as if each bone's
/// parent were at rest, so the children follow their parents naturally.
/// </summary>
public partial class JaruModel : Node3D
{
    private const float ModelScale = 0.9f; // the model is about 2 m with her flower; fairies are about 1.8
    private const float ThrowTime = 0.55f;

    // Material looks: gloss, rim, emission, outline
    private static readonly Dictionary<string, (float Gloss, float Rim, float Glow, bool Line)> Looks = new()
    {
        ["Eye"] = (0.25f, 0f, 0f, false), ["Shine"] = (0f, 0f, 0.4f, false), ["Mouth"] = (0f, 0f, 0f, false),
        ["Spine"] = (0f, 0.25f, 0f, false), ["Areole"] = (0f, 0.2f, 0f, false), ["Stamen"] = (0f, 0.2f, 0.1f, false),
        ["Stigma"] = (0f, 0.2f, 0.1f, false), ["Fruit"] = (0.25f, 0.35f, 0f, true), ["Brass"] = (0.8f, 0.4f, 0f, true),
        ["NightPetal"] = (0f, 0.3f, 0.18f, true), ["Sepal"] = (0f, 0.3f, 0.05f, true), ["WingDry"] = (0f, 0.5f, 0.25f, true),
        ["WingVein"] = (0f, 0f, 0f, false), ["ChitaWhite"] = (0f, 0.2f, 0f, false),
    };
    // Outline colors for the vertex-painted body (its material color is white)
    private static readonly Dictionary<string, Color> Ink = new() { ["CactusBody"] = new Color("17322a") };

    private Skeleton3D _skel;
    private FairyCharacter _me;
    private FairyRoster _roster;
    private readonly Dictionary<string, int> _bones = new();
    private readonly Dictionary<int, Quaternion> _turn = new();
    private readonly Dictionary<int, Vector3> _shift = new();

    private float _time, _walkTime, _flapTime;
    private float _walk, _air, _lift, _holdSmall, _hang, _cling, _windup;
    private float _rockThrow = 9f, _smallThrow = 9f; // seconds since each throw
    private HeavyObject _lastCarry;
    private bool _wasHoldingSmall;

    public override void _Ready()
    {
        var model = GD.Load<PackedScene>("res://Assets/Models/jaru.glb").Instantiate<Node3D>();
        model.Scale = Vector3.One * ModelScale;
        AddChild(model);
        _skel = FindSkeleton(model);
        for (int i = 0; i < _skel.GetBoneCount(); i++) _bones[_skel.GetBoneName(i)] = i;
        Dress(model);
        for (Node n = GetParent(); n != null; n = n.GetParent())
        {
            if (n is FairyCharacter f) _me ??= f;
            if (n is FairyRoster r) { _roster = r; break; }
        }
    }

    private static Skeleton3D FindSkeleton(Node n)
    {
        if (n is Skeleton3D s) return s;
        foreach (var c in n.GetChildren())
            if (FindSkeleton(c) is { } found) return found;
        return null;
    }

    // ---------------------------------------------------------------- materials

    private static readonly Shader Toon = GD.Load<Shader>("res://Assets/Shaders/toon.gdshader");
    private static readonly Shader Translucent = GD.Load<Shader>("res://Assets/Shaders/toon_translucent.gdshader");
    private static readonly Shader Outline = GD.Load<Shader>("res://Assets/Shaders/toon_outline.gdshader");

    private static void Dress(Node n)
    {
        if (n is MeshInstance3D mesh)
        {
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                var source = mesh.Mesh.SurfaceGetMaterial(i);
                var color = source is BaseMaterial3D b ? b.AlbedoColor : Colors.White;
                mesh.SetSurfaceOverrideMaterial(i, ToonMaterial(color, source?.ResourceName ?? ""));
            }
        }
        foreach (var c in n.GetChildren()) Dress(c);
    }

    private static ShaderMaterial ToonMaterial(Color color, string name)
    {
        var look = Looks.TryGetValue(name, out var l) ? l : (0f, 0.35f, 0f, true);
        var m = new ShaderMaterial { Shader = name == "WingDry" ? Translucent : Toon };
        m.SetShaderParameter("albedo", new Vector3(color.R, color.G, color.B));
        m.SetShaderParameter("gloss", look.Item1);
        m.SetShaderParameter("rim_strength", look.Item2);
        m.SetShaderParameter("emission", look.Item3);
        if (name is "NightPetal" or "Stamen" or "Stigma")
            m.SetShaderParameter("shadow_tint", new Vector3(0.8f, 0.78f, 0.84f)); // white petals stay white in shade
        if (look.Item4)
        {
            var ink = Ink.TryGetValue(name, out var c) ? c : color.Darkened(0.72f);
            ink = Ink.ContainsKey(name) ? ink : new Color(ink.R * 0.85f, ink.G * 0.85f, ink.B * 1.1f + 0.03f);
            var line = new ShaderMaterial { Shader = Outline };
            line.SetShaderParameter("color", new Vector3(ink.R, ink.G, ink.B));
            m.NextPass = line;
        }
        return m;
    }

    // ---------------------------------------------------------------- animation

    /// <summary>What Jaru is doing this frame; everything her pose depends on.</summary>
    public readonly record struct State(bool Airborne, float Speed, bool Lifting, bool HoldingSmall,
        bool Hanging, bool Clinging, float Charge);

    /// <summary>Called every frame with what the fairy is doing, as observed from her motion.</summary>
    public void Animate(float dt, bool airborne, float speed)
    {
        if (_me == null) return;
        var small = _roster?[FairyType.Small];
        bool holdingSmall = small != null && small.HeldBy == _me;
        var carry = _me.Carrying;
        // Throws are seen on every peer as the thing leaving her hands in flight
        if (_lastCarry != null && carry == null && _lastCarry.Thrown) StartThrow(false);
        if (_wasHoldingSmall && !holdingSmall && small is { Launched: true }) StartThrow(true);
        _lastCarry = carry;
        _wasHoldingSmall = holdingSmall;
        float charge = _me.Role == ControlRole.LocalPlayer ? _roster?.Game?.Strength?.Charge ?? 0 : 0;
        Pose(dt, new State(airborne && !_me.Hanging && !_me.Clinging, speed, carry != null, holdingSmall,
            _me.Hanging, _me.Clinging, charge));
    }

    /// <summary>Starts the throw swing: of Small (one arm) or of a stone (both arms).</summary>
    public void StartThrow(bool small)
    {
        if (small) _smallThrow = 0;
        else _rockThrow = 0;
    }

    /// <summary>Poses the skeleton for this frame's state, easing from the previous one.</summary>
    public void Pose(float dt, State s)
    {
        if (_skel == null) return;
        _time += dt;
        _turn.Clear();
        _shift.Clear();
        _rockThrow += dt;
        _smallThrow += dt;
        Ease(ref _air, s.Airborne ? 1 : 0, 6, dt);
        Ease(ref _walk, s.Airborne ? 0 : Mathf.Clamp(s.Speed / 5f, 0, 1), 5, dt);
        Ease(ref _lift, s.Lifting ? 1 : 0, 6, dt);
        Ease(ref _holdSmall, s.HoldingSmall ? 1 : 0, 6, dt);
        Ease(ref _hang, s.Hanging ? 1 : 0, 8, dt);
        Ease(ref _cling, s.Clinging ? 1 : 0, 8, dt);
        Ease(ref _windup, s.Charge, 10, dt);
        _walkTime += dt * (3.5f + s.Speed * 1.5f);
        _flapTime += dt * Mathf.Lerp(4f, 26f, _air);

        float step = Mathf.Sin(_walkTime);
        float breathe = Mathf.Sin(_time * 1.8f);

        // Arms: forward (around X: down -> front -> up), out (away from the body), elbow bend
        float swing = 0.55f * step * _walk;
        var armR = new ArmPose(-swing, 0.06f + 0.03f * breathe, 0.1f);
        var armL = new ArmPose(swing, 0.06f + 0.03f * breathe, 0.1f);
        armR = armR.Lerp(new ArmPose(0.3f, 0.95f, 0.2f), _air);
        armL = armL.Lerp(new ArmPose(0.3f, 0.95f, 0.2f), _air);
        // Lifting a stone: both arms reach forward under it, a little wobble from the strain
        float strain = 0.04f * Mathf.Sin(_time * 21f) * _lift;
        armR = armR.Lerp(new ArmPose(0.95f + strain, -0.25f, 0.5f), _lift);
        armL = armL.Lerp(new ArmPose(0.95f - strain, -0.25f, 0.5f), _lift);
        // Holding Small on her head: the right hand steadies her from above
        armR = armR.Lerp(new ArmPose(2.75f, -0.35f, 1.0f), _holdSmall);
        // Charged wind-up: the stone goes up over her head, or Small is pulled back
        armR = armR.Lerp(new ArmPose(2.9f, 0.05f, 0.5f), _windup * Mathf.Max(_lift, _holdSmall));
        armL = armL.Lerp(new ArmPose(2.9f, 0.05f, 0.5f), _windup * _lift);
        // Hanging on a rope: both arms straight up; clinging: arms forward against the wall
        armR = armR.Lerp(new ArmPose(3.0f, -0.1f, 0.1f), _hang).Lerp(new ArmPose(1.5f, 0.35f, 0.3f), _cling);
        armL = armL.Lerp(new ArmPose(3.0f, -0.1f, 0.1f), _hang).Lerp(new ArmPose(1.5f, 0.35f, 0.3f), _cling);
        // Throws: a fast swing from over the head to the front, then back to the pose underneath
        float rock = Throw(_rockThrow), toss = Throw(_smallThrow);
        if (rock > 0)
        {
            var swingPose = new ArmPose(Mathf.Lerp(2.9f, 0.7f, Swing(_rockThrow)), 0f, 0.2f);
            armR = armR.Lerp(swingPose, rock);
            armL = armL.Lerp(swingPose, rock);
        }
        if (toss > 0) armR = armR.Lerp(new ArmPose(Mathf.Lerp(3.0f, 0.5f, Swing(_smallThrow)), 0.15f, 0.3f), toss);
        PoseArm("R", 1, armR);
        PoseArm("L", -1, armL);

        // Body: bob and waddle while walking, lean into the walk, lean back under a load,
        // lunge forward with a throw
        float lean = -0.08f * _walk + 0.12f * _lift - 0.15f * _air + 0.18f * _windup
            - 0.35f * Mathf.Max(rock, toss * 0.6f) * Mathf.Sin(Mathf.Pi * Swing(Mathf.Max(0, Mathf.Min(_rockThrow, _smallThrow))));
        float waddle = 0.09f * step * _walk;
        Turn("Body", new Quaternion(Vector3.Right, lean) * new Quaternion(Vector3.Back, waddle));
        Shift("Body", new Vector3(0, Mathf.Abs(step) * 0.05f * _walk + 0.012f * breathe * (1 - _walk) - 0.04f * _lift, 0));
        Turn("Head", new Quaternion(Vector3.Back, -waddle * 0.6f) * new Quaternion(Vector3.Right, 0.03f * breathe - lean * 0.3f));

        // Feet: step forward and up in turn; dangle in the air
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "R" : "L";
            float phase = i == 0 ? step : -step;
            float lift = Mathf.Max(0, Mathf.Cos(_walkTime + (i == 0 ? 0 : Mathf.Pi))) * 0.1f * _walk;
            Shift($"Foot_{side}", new Vector3(0, lift + 0.06f * _air, -0.17f * phase * _walk));
            Turn($"Foot_{side}", new Quaternion(Vector3.Right, -0.35f * phase * _walk + 0.45f * _air));
        }

        // Wings: a lazy flutter on the ground, a fast beat in the air
        float flap = Mathf.Sin(_flapTime) * Mathf.Lerp(0.12f, 0.7f, _air);
        Turn("Wing_R", new Quaternion(Vector3.Up, 0.25f - flap));
        Turn("Wing_L", new Quaternion(Vector3.Up, -0.25f + flap));

        Apply();
    }

    private readonly record struct ArmPose(float Forward, float Out, float Elbow)
    {
        public ArmPose Lerp(ArmPose to, float t) => new(
            Mathf.Lerp(Forward, to.Forward, t), Mathf.Lerp(Out, to.Out, t), Mathf.Lerp(Elbow, to.Elbow, t));
    }

    private void PoseArm(string side, float sign, ArmPose p)
    {
        Turn($"UpperArm_{side}", new Quaternion(Vector3.Right, p.Forward) * new Quaternion(Vector3.Back, sign * p.Out));
        Turn($"ForeArm_{side}", new Quaternion(Vector3.Right, p.Elbow));
    }

    /// <summary>Weight of a throw over time: on at once, fading out by the end.</summary>
    private static float Throw(float t) => t >= ThrowTime ? 0 : 1 - Mathf.SmoothStep(0.5f * ThrowTime, ThrowTime, t);

    /// <summary>Progress of the arm swing: quick at first, done by 40% of the throw.</summary>
    private static float Swing(float t) => Mathf.Clamp(t / (0.4f * ThrowTime), 0, 1);

    private static void Ease(ref float value, float target, float rate, float dt) =>
        value = Mathf.MoveToward(value, target, dt * rate);

    private void Turn(string bone, Quaternion q)
    {
        if (_bones.TryGetValue(bone, out int i)) _turn[i] = q;
    }

    private void Shift(string bone, Vector3 offset)
    {
        if (_bones.TryGetValue(bone, out int i)) _shift[i] = offset;
    }

    /// <summary>Sets every bone from its rest pose plus this frame's skeleton-space turn and shift.</summary>
    private void Apply()
    {
        for (int i = 0; i < _skel.GetBoneCount(); i++)
        {
            var rest = _skel.GetBoneRest(i);
            int parent = _skel.GetBoneParent(i);
            var parentRest = parent >= 0 ? _skel.GetBoneGlobalRest(parent).Basis.Orthonormalized() : Basis.Identity;
            var toParent = parentRest.Inverse();
            var rotation = rest.Basis.GetRotationQuaternion();
            if (_turn.TryGetValue(i, out var q))
                rotation = (toParent * new Basis(q) * parentRest).GetRotationQuaternion() * rotation;
            var position = rest.Origin;
            if (_shift.TryGetValue(i, out var d)) position += toParent * (d / ModelScale);
            _skel.SetBonePoseRotation(i, rotation.Normalized());
            _skel.SetBonePosePosition(i, position);
        }
    }
}
