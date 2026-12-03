using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A gate that opens (sinks into the ground) while all of its triggers are active.
/// Set <see cref="Triggers"/> in the Inspector to plates, flower switches, etc.
/// The host decides the state and replicates it. Origin at the bottom center.
/// </summary>
public partial class Door : AnimatableBody3D
{
    [Export] public Vector3 Size { get; set; } = new(4, 6, 1);
    [Export] public Godot.Collections.Array<NodePath> Triggers { get; set; } = new();
    [Export] public Color Color { get; set; } = new(0.5f, 0.32f, 0.18f);

    /// <summary>Once opened it never closes again, so nobody who held it open is left behind.</summary>
    [Export] public bool StaysOpen { get; set; }

    /// <summary>True on the host, which decides when the door opens.</summary>
    public bool Simulate { get; set; }

    /// <summary>Host: keep it open for good, whatever its triggers do.</summary>
    public bool Latched { get; set; }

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

    public override void _Ready()
    {
        _closedPosition = Position;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Size }, Position = new Vector3(0, Size.Y / 2, 0) });
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = Size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Color },
            Position = new Vector3(0, Size.Y / 2, 0),
        });

        foreach (var path in Triggers)
        {
            if (GetNodeOrNull(path) is ITrigger trigger) _triggers.Add(trigger);
            else GD.PushWarning($"{Name}: trigger '{path}' not found or not a trigger");
        }

        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Open"));
        _ready = true;
        if (_open) Animate();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Simulate) return;
        Open = Latched || _triggers.Count > 0 && _triggers.All(t => t.IsActive);
        if (Open && StaysOpen) Latched = true;
    }

    private void Animate()
    {
        _tween?.Kill();
        _tween = CreateTween();
        var target = _closedPosition + (_open ? Vector3.Down * (Size.Y + 0.2f) : Vector3.Zero);
        _tween.TweenProperty(this, "position", target, 0.8).SetTrans(Tween.TransitionType.Sine);
    }
}
