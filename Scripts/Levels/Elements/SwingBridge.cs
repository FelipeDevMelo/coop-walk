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
/// The host decides how far it is raised (<see cref="Drop"/>, <see cref="Locked"/>). Every peer
/// then moves it like a real rope bridge: the swing follows on a spring (it bounces when stopped
/// and slams when let go), the deck sags in the middle once laid across, and it sways side to side
/// with the wind and with every fairy stepping on or off.
/// </summary>
public partial class SwingBridge : TongueTarget, IHostSimulated, ITrigger, IKept
{
    private const float RaisePerSecond = 0.25f;
    private const float FallPerSecond = 1.2f;
    private const float Width = 4f;
    private const int Segments = 14;
    private const float Sag = 1.3f;
    private const float SwingStiffness = 28f, SwingDamping = 3.2f;
    private const float SwayStiffness = 5f, SwayDamping = 1.1f;

    [Export] public float Length { get; set; } = 24f;

    /// <summary>How far below level the deck lies when laid across (its loose end rests lower).</summary>
    [Export] public float RestPitchDegrees { get; set; }

    /// <summary>0 = laid across the gap, 1 = hanging down the far wall.</summary>
    [Export] public float Drop { get; set; } = 1f;

    [Export] public bool Locked { get; set; }

    public bool Simulate { get; set; }
    public bool IsActive => Locked;

    public override Vector3 GrabPoint => ToGlobal(Point(1f, 0.3f));

    /// <summary>Where the loose end rests once laid across: a stone here locks it.</summary>
    public Vector3 RestEnd => ToGlobal(new Basis(Vector3.Right, Mathf.DegToRad(RestPitchDegrees)) * new Vector3(0, 0, Length - 1f));

    /// <summary>A good place to stand on the near side and catch the knot with the tongue.</summary>
    public Vector3 TongueSpot => RestEnd + GlobalBasis.Z * 4f;

    private float _swing = 90f, _swingVelocity; // degrees below level, as drawn
    private float _sway, _swayVelocity;         // sideways, metres at the middle
    private int _onDeck;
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
            _swing = RestPitchDegrees; // already across, not falling into place
            Apply();
        }
    }

    public override void _Ready()
    {
        var wood = Props.Rough(new Color("5B4433"), 0.5f);
        var rope = new StandardMaterial3D { AlbedoColor = new Color("8C7A5C"), Roughness = 1f };
        _deck = new AnimatableBody3D { SyncToPhysics = false };
        AddChild(_deck);
        for (int i = 0; i < Segments; i++)
        {
            var shape = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Width, 0.4f, Length / Segments * 1.04f) } };
            _deck.AddChild(shape);
            _shapes.Add(shape);
            for (int k = 0; k < 2; k++)
            {
                var plank = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Width * (i % 4 == 1 && k == 0 ? 0.8f : 1f), 0.3f, Length / Segments * 0.42f) }, MaterialOverride = wood };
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

        _swing = Mathf.Lerp(RestPitchDegrees, 90f, Drop);
        Apply();
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":Drop", ":Locked"));
    }

    public override bool Catches(Vector3 point)
    {
        // The loose half of the deck: the tongue slides to the knot from there
        var local = ToLocal(point);
        for (float s = 0.5f; s <= 1.001f; s += 0.05f)
            if (local.DistanceTo(Point(s, 0.2f)) < Width * 0.75f) return true;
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
        float dt = (float)delta, t = Time.GetTicksMsec() / 1000f;

        // The swing chases the host's value on a spring: a bounce at the top, a slam at the bottom
        float target = Mathf.Lerp(RestPitchDegrees, 90f, Drop);
        _swingVelocity += ((target - _swing) * SwingStiffness - _swingVelocity * SwingDamping) * dt;
        _swing += _swingVelocity * dt;
        if (_swing > 90f) { _swing = 90f; _swingVelocity *= -0.25f; }       // the far wall
        if (_swing < RestPitchDegrees) { _swing = RestPitchDegrees; _swingVelocity *= -0.3f; } // the near ground

        // Sway: wind, the jolt of moving, and fairies stepping on or off
        int onDeck = GetTree().GetNodesInGroup(FairyCharacter.Group).OfType<FairyCharacter>().Count(OnDeck);
        if (onDeck != _onDeck) _swayVelocity += (onDeck > _onDeck ? 0.9f : -0.6f) * (t % 2 < 1 ? 1 : -1);
        _onDeck = onDeck;
        float wind = 0.08f * Mathf.Sin(t * 0.7f) + 0.04f * Mathf.Sin(t * 1.9f);
        _swayVelocity += ((wind - _sway) * SwayStiffness - _swayVelocity * SwayDamping) * dt + _swingVelocity * 0.004f * dt * 60f;
        _sway += _swayVelocity * dt;
        Apply();
    }

    private bool OnDeck(FairyCharacter fairy)
    {
        var local = ToLocal(fairy.GlobalPosition);
        float s = Mathf.Clamp(local.Z / Length, 0, 1);
        return local.Z > 0 && local.Z < Length && local.DistanceTo(Point(s, 0)) < Width * 0.7f;
    }

    /// <summary>A point of the deck as drawn, at fraction <paramref name="s"/> from the hinge, <paramref name="up"/> above it.</summary>
    private Vector3 Point(float s, float up, float side = 0)
    {
        float laid = 1f - Mathf.Clamp((_swing - RestPitchDegrees) / 25f, 0, 1); // sag and sway only when across
        var straight = new Basis(Vector3.Right, Mathf.DegToRad(_swing)) * new Vector3(0, 0, Length * s);
        float belly = 4 * s * (1 - s);
        float roll = _sway * belly * 0.35f * laid;
        return straight + new Vector3(_sway * belly * laid + side * Mathf.Cos(roll), -Sag * belly * laid + up + side * Mathf.Sin(roll), 0);
    }

    private void Apply()
    {
        for (int i = 0; i < Segments; i++)
        {
            float s0 = i / (float)Segments, s1 = (i + 1) / (float)Segments, mid = (s0 + s1) / 2;
            var a = Point(s0, 0);
            var b = Point(s1, 0);
            var basis = Frame(b - a, _sway * 4 * mid * (1 - mid) * 0.35f);
            _shapes[i].Transform = new Transform3D(basis, (a + b) / 2 - basis.Y * 0.2f);
            for (int k = 0; k < 2; k++)
            {
                var at = a.Lerp(b, 0.25f + k * 0.5f);
                var jitter = new Basis(Vector3.Up, ((i * 2 + k) % 5 - 2) * 0.04f);
                _planks[i * 2 + k].Transform = new Transform3D(basis * jitter, at - basis.Y * 0.12f);
            }
            for (int side = 0; side < 2; side++)
            {
                float off = (side == 0 ? -1 : 1) * (Width / 2 + 0.1f);
                // The hand ropes sag a little more than the deck between posts
                var ra = Point(s0, 1.1f, off) + Vector3.Down * 0.15f * Mathf.Sin(s0 * Mathf.Pi * Segments / 3);
                var rb = Point(s1, 1.1f, off) + Vector3.Down * 0.15f * Mathf.Sin(s1 * Mathf.Pi * Segments / 3);
                var rbasis = Frame(rb - ra, 0);
                _ropes[i * 2 + side].Transform = new Transform3D(rbasis * Basis.FromScale(new Vector3(1, 1, ra.DistanceTo(rb))), (ra + rb) / 2);
            }
        }
        var end = Point(1f, 0);
        _end.Transform = new Transform3D(Frame(end - Point(0.95f, 0), 0), end);
    }

    /// <summary>A basis whose Z runs along <paramref name="along"/>, rolled about it.</summary>
    private static Basis Frame(Vector3 along, float roll)
    {
        var z = along.Normalized();
        var x = Vector3.Up.Cross(z);
        x = x.LengthSquared() < 0.0001f ? Vector3.Right : x.Normalized();
        var y = z.Cross(x);
        return new Basis(x, y, z).Rotated(z, roll);
    }
}
