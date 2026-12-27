using Godot;
using CoopWalk.Levels.Art;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A rope-and-plank bridge whose near ropes snapped: it hangs down the far wall from its hinge.
/// The frog's tongue catches the pink knot on its loose end: stuck, it holds the bridge where it is;
/// reeling hauls it up across the gap. Let go and it swings back down, unless a stone rests on the
/// loose end: then it locks in place for good. Origin at the hinge, the deck runs along local +Z.
///
/// The host decides how far it is raised (<see cref="Drop"/>, <see cref="Locked"/>). Every peer then moves it
/// as ropes and planks (<see cref="RopeDeck"/>): it hangs over the rock, comes up in a slack curve, dips and
/// tilts under each fairy, bounces when one lands, and falls loose when the tongue lets go.
/// </summary>
public partial class SwingBridge : TongueTarget, IHostSimulated, ITrigger, IKept
{
    private const float RaisePerSecond = 0.25f;
    private const float FallPerSecond = 1.2f;
    private const float Width = 4f;
    private const int Segments = 14;
    private const float HangingWind = 0.3f;                      // hanging it swings far: any more and it goes into the rock
    private const float Slack = 0.009f;                          // rope beyond the straight line: the sag at rest
    private const float StretchPerWeight = 0.003f, MostStretch = 0.018f;
    private const float StretchStiffness = 60f, StretchDamping = 5f, StretchPerJolt = 0.002f;

    /// <summary>Where the loose end rests once laid across, from the hinge (down is negative Y).</summary>
    [Export] public Vector3 Across { get; set; } = new(0, -4, 23);

    /// <summary>How much of the loose end lies on the ground of the near side.</summary>
    [Export] public float OnShore { get; set; } = 1.4f;

    /// <summary>0 = laid across the gap, 1 = hanging down the far wall.</summary>
    [Export] public float Drop { get; set; } = 1f;

    [Export] public bool Locked { get; set; }

    public bool Simulate { get; set; }
    public bool IsActive => Locked;

    public override Vector3 GrabPoint => ToGlobal(_end.Transform * new Vector3(0, 0.3f, 0));

    /// <summary>Where the loose end rests once laid across: a stone here locks it.</summary>
    public Vector3 RestEnd => ToGlobal(Across - Across.Normalized());

    /// <summary>A good place to stand on the near side and catch the knot with the tongue.</summary>
    public Vector3 TongueSpot => RestEnd + GlobalBasis.Z * 4f;

    /// <summary>The deck as it is now, at a fraction of its length from the hinge.</summary>
    public Vector3 DeckAt(float s) => ToGlobal(_ropeDeck.Point(s));

    private RopeDeck _ropeDeck;
    private Vector3 _held;       // where the loose end is held, as drawn
    private bool _loose = true;  // nothing holds the loose end
    private float _lastDrop = 1f;
    private float _stretch, _stretching;
    private float _time;         // its own clock, which also runs while it settles
    private readonly HashSet<FairyCharacter> _onDeck = new();
    private AnimatableBody3D _deck;
    private readonly List<CollisionShape3D> _shapes = new();
    private readonly List<MeshInstance3D> _planks = new();
    private readonly List<MeshInstance3D> _ropes = new();
    private Node3D _end;
    private Area3D _anchor;

    public int Kept
    {
        get => Locked ? 1 : 0;
        set
        {
            if (value == 0) return;
            Locked = true;
            Drop = 0;
            Settle(); // already across, not falling into place
        }
    }

    public override void _Ready()
    {
        _ropeDeck = new RopeDeck(Segments, farLip: 0.1f, shore: Across.Z - OnShore, shoreHeight: Across.Y);
        float length = Across.Length() * (1 + Slack);
        var wood = Props.Rough(new Color("5B4433"), 0.5f);
        var rope = new StandardMaterial3D { AlbedoColor = new Color("8C7A5C"), Roughness = 1f };
        _deck = new AnimatableBody3D { SyncToPhysics = false };
        AddChild(_deck);
        for (int i = 0; i < Segments; i++)
        {
            var shape = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Width, 0.4f, length / Segments * 1.05f) } };
            _deck.AddChild(shape);
            _shapes.Add(shape);
            for (int k = 0; k < 2; k++)
            {
                var plank = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Width * (i % 4 == 1 && k == 0 ? 0.8f : 1f), 0.3f, length / Segments * 0.42f) }, MaterialOverride = wood };
                AddChild(plank);
                _planks.Add(plank);
            }
            for (int side = 0; side < 2; side++)
            {
                var piece = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.1f, 0.1f, 1f) }, MaterialOverride = rope };
                AddChild(piece);
                _ropes.Add(piece);
            }
        }
        foreach (float side in new[] { -1f, 1f })
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.4f, Height = 4f, RadialSegments = 7 },
                MaterialOverride = wood,
                Position = new Vector3(side * (Width / 2 + 0.6f), 1.2f, -0.6f),
            });

        _end = new Node3D();
        AddChild(_end);
        AddKnot(_end, new Vector3(0, 0.35f, 0), 1.3f);
        _anchor = new Area3D { Monitorable = false };
        _anchor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Width + 1, 2.5f, 3.5f) }, Position = new Vector3(0, 1f, -1f) });
        _end.AddChild(_anchor);

        Settle();
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":Drop", ":Locked"));
    }

    public override bool Catches(Vector3 point)
    {
        // The loose half of the deck: the tongue slides to the knot from there
        var local = ToLocal(point);
        for (float s = 0.5f; s <= 1.001f; s += 0.05f)
            if (local.DistanceTo(_ropeDeck.Point(s) + Vector3.Up * 0.2f) < Width * 0.75f) return true;
        return false;
    }

    public override void Step(bool held, bool reeling, float dt)
    {
        if (Locked) return;
        if (reeling) Drop = Mathf.MoveToward(Drop, 0f, RaisePerSecond * dt);
        else if (!held) Drop = Mathf.MoveToward(Drop, 1f, FallPerSecond * dt);
        if (Drop > 0.001f || !_anchor.GetOverlappingBodies().Any(b => b is HeavyObject { IsLifted: false })) return;
        Locked = true;
        GD.Print($"{Name} locked by a stone");
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        // Falling is the ropes' own doing: from the moment the host lets it go, nothing holds the loose end
        if (Drop > _lastDrop + 0.0001f || Drop > 0.999f) _loose = true;
        else if (Drop < _lastDrop - 0.0001f || Drop < 0.001f)
        {
            if (_loose) _held = _ropeDeck.Points[Segments];
            _loose = false;
        }
        _lastDrop = Drop;
        if (!_loose) _held = _held.Lerp(HeldAt(Drop), 1 - Mathf.Exp(-9 * dt));

        float weight = Weigh();
        _stretching += ((weight * StretchPerWeight - _stretch) * StretchStiffness - _stretching * StretchDamping) * dt;
        _stretch = Mathf.Clamp(_stretch + _stretching * dt, -Slack / 2, MostStretch);
        StepRopes(dt);
        Apply();
    }

    private void StepRopes(float dt)
    {
        _time += dt;
        float wind = 0.5f * Mathf.Sin(_time * 0.7f) + 0.35f * Mathf.Sin(_time * 1.9f);
        if (_loose) wind *= HangingWind;
        _ropeDeck.Step(dt, Across.Length() * (1 + Slack + _stretch), _loose ? null : _held, wind);
    }

    /// <summary>Every fairy on the deck presses it down where she stands, more so with each step and as she lands.</summary>
    private float Weigh()
    {
        float total = 0;
        foreach (var fairy in GetTree().GetNodesInGroup(FairyCharacter.Group).OfType<FairyCharacter>())
        {
            var (s, side, above) = _ropeDeck.Over(ToLocal(fairy.GlobalPosition));
            bool on = s is > 0.01f and < 0.99f && Mathf.Abs(side) < Width / 2 + 0.3f && above is > -0.6f and < 0.5f;
            if (!on)
            {
                _onDeck.Remove(fairy);
                continue;
            }
            float weight = (fairy.Fairy == FairyType.Heavy ? 1.6f : 0.8f) + (fairy.Riding >= 0 || fairy.Carrying != null ? 0.8f : 0);
            if (_onDeck.Add(fairy))
            {
                float jolt = weight * Mathf.Clamp(-fairy.Velocity.Y, 1f, 9f);
                _ropeDeck.Kick(s, -jolt * 0.25f);
                _stretching += jolt * StretchPerJolt;
            }
            bool walks = new Vector2(fairy.Velocity.X, fairy.Velocity.Z).Length() > 1f;
            _ropeDeck.Press(s, side, weight * (walks ? 1 + 0.45f * Mathf.Sin(_time * 11f) : 1f));
            total += weight;
        }
        return total;
    }

    /// <summary>
    /// Where the tongue holds the loose end: from hanging along an arc over the gap, then over the near edge
    /// and down on it, never through the ground.
    /// </summary>
    private Vector3 HeldAt(float drop)
    {
        float reach = Across.Length(), rest = Mathf.Atan2(-Across.Y, Across.Z);
        float pitch = Mathf.Lerp(rest, Mathf.Pi / 2, drop);
        float over = 1.6f * Mathf.SmoothStep(0f, 0.06f, drop) * (1 - Mathf.SmoothStep(0.1f, 0.35f, drop));
        reach -= 1.5f * 4 * drop * (1 - drop);
        var at = new Vector3(0, -Mathf.Sin(pitch) * reach + over, Mathf.Cos(pitch) * reach);
        if (at.Z > Across.Z - OnShore) at.Y = Mathf.Max(at.Y, Across.Y);
        return at;
    }

    /// <summary>At rest where <see cref="Drop"/> says, without the way there.</summary>
    private void Settle()
    {
        if (_ropeDeck == null) return;
        _lastDrop = Drop;
        _loose = Drop > 0.999f;
        _held = HeldAt(Drop);
        _ropeDeck.Lay(_held);
        for (int i = 0; i < 150; i++) StepRopes(1 / 60f);
        Apply();
    }

    private void Apply()
    {
        var points = _ropeDeck.Points;
        for (int i = 0; i < Segments; i++)
        {
            var (a, b) = (points[i], points[i + 1]);
            var basis = RopeDeck.Frame(b - a, (_ropeDeck.Roll[i] + _ropeDeck.Roll[i + 1]) / 2);
            _shapes[i].Transform = new Transform3D(basis, (a + b) / 2 - basis.Y * 0.2f);
            for (int k = 0; k < 2; k++)
            {
                var jitter = new Basis(Vector3.Up, ((i * 2 + k) % 5 - 2) * 0.04f);
                _planks[i * 2 + k].Transform = new Transform3D(basis * jitter, a.Lerp(b, 0.25f + k * 0.5f) - basis.Y * 0.12f);
            }
            for (int side = 0; side < 2; side++)
            {
                float off = (side == 0 ? -1 : 1) * (Width / 2 + 0.1f);
                var (ra, rb) = (HandRope(i, off), HandRope(i + 1, off));
                _ropes[i * 2 + side].Transform = new Transform3D(RopeDeck.Frame(rb - ra, 0) * Basis.FromScale(new Vector3(1, 1, ra.DistanceTo(rb))), (ra + rb) / 2);
            }
        }
        var end = points[Segments];
        _end.Transform = new Transform3D(RopeDeck.Frame(end - points[Segments - 1], 0), end);
    }

    /// <summary>The hand ropes run over the deck's edges and sag a little more than it between posts.</summary>
    private Vector3 HandRope(int joint, float off)
    {
        var points = _ropeDeck.Points;
        var frame = RopeDeck.Frame(points[Mathf.Min(joint + 1, Segments)] - points[Mathf.Max(joint - 1, 0)], _ropeDeck.Roll[joint]);
        return points[joint] + frame * new Vector3(off, 1.1f - 0.15f * Mathf.Abs(Mathf.Sin(joint * Mathf.Pi / 3)), 0);
    }
}
