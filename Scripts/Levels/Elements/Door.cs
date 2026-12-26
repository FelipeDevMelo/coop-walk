using Godot;
using CoopWalk.Levels.Art;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A gate that opens (sinks into the ground) while all of its triggers are active.
/// Set <see cref="Triggers"/> in the Inspector to plates, flower switches, etc.
/// The host decides the state and replicates it. Origin at the bottom center.
/// </summary>
public partial class Door : AnimatableBody3D, IHostSimulated, ITrigger, IKept
{
    [Export] public Vector3 Size { get; set; } = new(4, 6, 1);
    [Export] public Godot.Collections.Array<NodePath> Triggers { get; set; } = new();
    [Export] public Color Color { get; set; } = new(0.5f, 0.32f, 0.18f);

    /// <summary>Once opened it never closes again, so nobody who held it open is left behind.</summary>
    [Export] public bool StaysOpen { get; set; }

    /// <summary>Not one of the area's gates: finishing the area leaves it as it is, for the group to find.</summary>
    [Export] public bool Secret { get; set; }

    /// <summary>Another door on the way to this one: until that is open, bots do not see this as something to do.</summary>
    [Export] public NodePath After { get; set; } = "";

    /// <summary>
    /// The closed room behind a gate that only Jaru can open (a rope), relative to the closed gate and with
    /// the doorway in it: the gate stays open while she is there, or nobody could let her out.
    /// </summary>
    [Export] public Aabb HeavyRoom { get; set; }

    /// <summary>True on the host, which decides when the door opens.</summary>
    public bool Simulate { get; set; }

    /// <summary>Host: keep it open for good, whatever its triggers do.</summary>
    public bool Latched { get; set; }

    /// <summary>As a trigger (for a checkpoint, a healing zone): active while open.</summary>
    public bool IsActive => Open;

    /// <summary>
    /// Triangles, relative to the door, that bots may walk on once it is open (a stair that only exists
    /// then). The bot map cuts them out while it is closed, like the ground under any door.
    /// </summary>
    public virtual Vector3[] WalkableWhenOpen => System.Array.Empty<Vector3>();

    private readonly List<ITrigger> _triggers = new();
    private Vector3 _closedPosition;
    private bool _open;
    private bool _ready;
    private Tween _tween;

    [Export]
    public bool Open
    {
        get => _open;
        set
        {
            if (_open == value) return;
            _open = value;
            if (_ready) Animate();
            GD.Print($"{Name} {(value ? "opens" : "closes")}");
        }
    }

    /// <summary>Where the door's box is while closed, in world space (also while it is open or moving).</summary>
    public Transform3D ClosedTransform =>
        (GetParentOrNull<Node3D>()?.GlobalTransform ?? Transform3D.Identity) * new Transform3D(Basis, _closedPosition);

    public int Kept { get => Latched ? 1 : 0; set => Open = Latched = value != 0; }

    public override void _Ready()
    {
        _closedPosition = Position;
        Build();

        foreach (var path in Triggers)
        {
            if (GetNodeOrNull(path) is ITrigger trigger) _triggers.Add(trigger);
            else GD.PushWarning($"{Name}: trigger '{path}' not found or not a trigger");
        }

        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Open"));
        _ready = true;
        if (_open) Animate();
    }

    /// <summary>What closes the way: a wall of logs.</summary>
    protected virtual void Build()
    {
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Size }, Position = new Vector3(0, Size.Y / 2, 0) });
        BuildLogs();
    }

    /// <summary>A palisade of logs tied with two bands, filling the door's box.</summary>
    private void BuildLogs()
    {
        bool alongX = Size.X >= Size.Z;
        float width = alongX ? Size.X : Size.Z;
        float depth = alongX ? Size.Z : Size.X;
        int count = Mathf.Max(1, Mathf.RoundToInt(width / 0.6f));
        float step = width / count;
        var bark = Props.Rough(Color, 0.5f);
        for (int i = 0; i < count; i++)
        {
            float offset = -width / 2 + step * (i + 0.5f);
            float height = Size.Y - (i % 3) * 0.12f;
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = step * 0.52f, BottomRadius = step * 0.57f, Height = height, RadialSegments = 7, Rings = 1 },
                MaterialOverride = bark,
                Position = new Vector3(alongX ? offset : 0, height / 2, alongX ? 0 : offset),
            });
        }
        var band = Props.Rough(Color.Darkened(0.4f), 0.5f);
        foreach (float at in new[] { 0.2f, 0.75f })
        {
            var size = new Vector3(width, 0.22f, Mathf.Max(depth, step * 1.15f));
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = alongX ? size : new Vector3(size.Z, size.Y, size.X) },
                MaterialOverride = band,
                Position = new Vector3(0, Size.Y * at, 0),
            });
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Simulate) return;
        Open = Latched || _triggers.Count > 0 && _triggers.All(t => t.IsActive) || HeavyInside();
        if (Open && StaysOpen) Latched = true;
    }

    private bool HeavyInside()
    {
        if (!HeavyRoom.HasVolume()) return false;
        var heavy = GetTree().GetNodesInGroup(FairyCharacter.Group).OfType<FairyCharacter>().FirstOrDefault(f => f.Fairy == FairyType.Heavy);
        if (heavy == null) return false;
        // Leaving, she must be clear of the logs before they rise; from outside, touching them is not being in
        var room = Open ? HeavyRoom.Grow(heavy.Radius + 0.2f) : HeavyRoom;
        return room.HasPoint(ClosedTransform.AffineInverse() * heavy.GlobalPosition);
    }

    /// <summary>Moves toward the state in <see cref="Open"/>.</summary>
    protected virtual void Animate()
    {
        _tween?.Kill();
        _tween = CreateTween();
        var target = _closedPosition + (_open ? Vector3.Down * (Size.Y + 0.2f) : Vector3.Zero);
        _tween.TweenProperty(this, "position", target, 0.8).SetTrans(Tween.TransitionType.Sine);
    }
}
