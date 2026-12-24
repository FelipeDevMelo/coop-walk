using Godot;
using CoopWalk.Levels.Art;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Magic;

/// <summary>
/// A heavy object (stone, boulder) that fairies can carry together.
/// Each carrier adds her strength (Heavy 3, others 1); the object lifts only when the total
/// reaches its weight. The host simulates it and replicates its position.
/// </summary>
public partial class HeavyObject : CharacterBody3D, IHostSimulated
{
    private const float Gravity = 20f;
    private const float FollowGain = 12f;
    private const float MaxSpeed = 10f;
    private const float LiftHeight = 0.3f;

    [Export] public string DisplayName { get; set; } = "Stone";
    [Export] public int Weight { get; set; } = 3;
    [Export] public float Size { get; set; } = 1.2f;

    /// <summary>True on the host, which runs the physics.</summary>
    public bool Simulate { get; set; }

    public List<FairyCharacter> Carriers { get; } = new();
    public int Strength => Carriers.Sum(c => c.Stats.Strength);
    public bool IsLifted => Carriers.Count > 0 && Strength >= Weight;

    /// <summary>Host: flying after a throw, able to break jars, until it lands.</summary>
    public bool Thrown { get; private set; }

    private FairyCharacter _thrower;
    // Fairies that let go while still inside the object: they pass through it until they step out
    private readonly List<FairyCharacter> _passing = new();
    private Vector3 _home;
    private float _flightTime;
    private Label3D _tag;
    private bool _wasLifted;

    public override void _Ready()
    {
        _home = Position;
        var size = Vector3.One * Size;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        var stone = Props.Place(this, "stone", Vector3.Zero, size);
        if (Weight > 3) stone.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
        // Carved marks on the faces: Jaru's emblem for what she can lift, with helpers for more
        for (int i = 0; i < 4; i++)
        {
            var mark = new Sprite3D
            {
                Texture = GameArt.Emblem(FairyType.Heavy),
                PixelSize = Size * 0.45f / GameArt.Emblem(FairyType.Heavy).GetWidth(),
                Modulate = Weight > 3 ? new Color(1f, 0.6f, 0.4f) : new Color(1f, 0.95f, 0.8f),
                Position = new Vector3(0, 0, Size / 2 + 0.02f).Rotated(Vector3.Up, Mathf.Pi / 2 * i),
                Rotation = new Vector3(0, Mathf.Pi / 2 * i, 0),
                DoubleSided = false,
            };
            AddChild(mark);
        }

        _tag = WorldLabels.Tag(22);
        _tag.Position = new Vector3(0, Size / 2 + 0.5f, 0);
        AddChild(_tag);
        UpdateTag();

        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":position"));
    }

    /// <summary>Applied on every peer, so collisions between carrier and object are ignored everywhere.</summary>
    public void AddCarrier(FairyCharacter fairy)
    {
        if (Carriers.Contains(fairy)) return;
        Carriers.Add(fairy);
        _passing.Remove(fairy);
        AddCollisionExceptionWith(fairy);
        fairy.AddCollisionExceptionWith(this);
        UpdateTag();
    }

    public void RemoveCarrier(FairyCharacter fairy)
    {
        if (!Carriers.Remove(fairy)) return;
        Separate(fairy);
        UpdateTag();
    }

    /// <summary>
    /// Collide with a former carrier again, but only once they no longer overlap: against a wall the
    /// object ends up inside the fairy, and solid again there the physics would push them into the map.
    /// </summary>
    private void Separate(FairyCharacter fairy)
    {
        if (!_passing.Contains(fairy)) _passing.Add(fairy);
        RestorePassed();
    }

    private void RestorePassed()
    {
        for (int i = _passing.Count - 1; i >= 0; i--)
        {
            var fairy = _passing[i];
            if (Overlaps(fairy) || (Thrown && fairy == _thrower)) continue;
            RemoveCollisionExceptionWith(fairy);
            fairy.RemoveCollisionExceptionWith(this);
            _passing.RemoveAt(i);
        }
    }

    private bool Overlaps(FairyCharacter fairy)
    {
        var d = fairy.GlobalPosition - GlobalPosition;
        float reach = Size / 2 + fairy.Radius + 0.05f;
        return Mathf.Abs(d.X) < reach && Mathf.Abs(d.Z) < reach &&
               d.Y < Size / 2 + 0.05f && d.Y + fairy.BodyHeight > -Size / 2 - 0.05f;
    }

    /// <summary>Host: throw it. It passes through the thrower until it lands.</summary>
    public void Launch(Vector3 velocity, FairyCharacter thrower)
    {
        Velocity = velocity;
        Thrown = true;
        _thrower = thrower;
        _flightTime = 0;
        AddCollisionExceptionWith(thrower);
        thrower.AddCollisionExceptionWith(this);
    }

    /// <summary>Host: back to where it lay when the level began.</summary>
    public void GoHome()
    {
        if (Thrown) Land();
        Position = _home;
        Velocity = Vector3.Zero;
    }

    private void Land()
    {
        Thrown = false;
        if (!Carriers.Contains(_thrower)) Separate(_thrower);
        _thrower = null;
    }

    /// <summary>At rest the carved marks say enough; while someone pulls, dots show how much is missing.</summary>
    private void UpdateTag()
    {
        if (_tag == null) return;
        int strength = Mathf.Min(Strength, Weight);
        _tag.Visible = Carriers.Count > 0 && !IsLifted;
        _tag.Text = new string('\u25cf', strength) + new string('\u25cb', Weight - strength);
        _tag.Modulate = UiTheme.Gold;
    }

    public override void _PhysicsProcess(double delta)
    {
        // Every peer: each one simulates its own fairy against this object
        if (_passing.Count > 0) RestorePassed();
        if (!Simulate) return;
        float dt = (float)delta;

        if (Thrown && (IsLifted || (_flightTime += dt) > 0.15f && IsOnFloor())) Land();

        Vector3 vel;
        if (Thrown)
        {
            vel = Velocity + Vector3.Down * Gravity * dt;
        }
        else if (IsLifted)
        {
            // Float in front of the carriers, slightly off the ground
            var target = Vector3.Zero;
            float groundY = 0;
            foreach (var c in Carriers)
            {
                target += c.GlobalPosition + c.Forward * (c.Radius + Size / 2 + 0.15f);
                groundY += c.GlobalPosition.Y;
            }
            target /= Carriers.Count;
            target.Y = groundY / Carriers.Count + Size / 2 + LiftHeight;
            vel = ((target - GlobalPosition) * FollowGain).LimitLength(MaxSpeed);
        }
        else
        {
            vel = new Vector3(0, Velocity.Y - Gravity * dt, 0);
        }
        Velocity = vel;
        MoveAndSlide();

        // A strong throw can send it into a pit or off the map: put it back where it started
        if (GlobalPosition.Y < Level.ActiveFallLimit)
        {
            GoHome();
            GD.Print($"{Name} fell and returns to its place");
        }

        if (IsLifted != _wasLifted)
        {
            _wasLifted = IsLifted;
            GD.Print($"{DisplayName} {(IsLifted ? "lifted" : "dropped")}");
        }
    }
}
