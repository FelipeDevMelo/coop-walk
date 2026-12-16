using Godot;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// Heavy throws something at a target: a stone (or Small) at a jar, or Small onto a plate she cannot
/// walk to. Fetch, get in range, charge while facing it, throw, watch. A miss sends her back for
/// another go with a steadier aim; after a few she gives up.
/// </summary>
public sealed class ThrowTask : BotTask
{
    private const int MaxAttempts = 4;
    private const float ChargeSeconds = 0.9f;
    private const float WatchSeconds = 2.5f;
    private const float BestRange = 8f;
    private const float FarthestRange = 14f;

    private enum Phase { Fetch, Approach, Charge, Watch }

    private readonly RandomNumberGenerator _rng = new();
    private Phase _phase;
    private float _timer;
    private int _attempts;
    private HeavyObject _stone;
    private bool _small;
    private float _backOff;
    private const float BackOffSeconds = 1.2f;
    private const int MaxBlocks = 3; // after this many, throw anyway
    private int _blocks;

    public ThrowTask(Affordance target) : base(target) { }

    public override string Describe => Target.Kind == AffordanceKind.ThrowSmall
        ? $"throws Small onto the {Target.Label}"
        : $"throws {(_small ? "Small" : "a stone")} at the {Target.Label}";

    /// <summary>Did the last throw miss (the mind shows it)?</summary>
    public bool JustMissed { get; private set; }

    private Vector3 Aim => Target.Element is Jar ? Target.Element.GlobalPosition + Vector3.Up * 0.5f : Target.Element.GlobalPosition + Vector3.Up * 0.1f;

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        JustMissed = false;
        if (Target.IsDone && _phase != Phase.Watch) return TaskStatus.Done;
        return _phase switch
        {
            Phase.Fetch => Fetch(),
            Phase.Approach => Approach(),
            Phase.Charge => Charge(dt),
            _ => Watch(dt),
        };
    }

    private TaskStatus Fetch()
    {
        if (Holding())
        {
            _phase = Phase.Approach;
            ResetProgress();
            return TaskStatus.Working;
        }
        var small = Game.Roster[FairyType.Small];
        if (_stone == null && !_small)
        {
            _stone = Target.Kind == AffordanceKind.ThrowSmall ? null : FreeStone();
            _small = _stone == null;
            if (_small && !Director.TryReserve(small, Me, Commanded)) return Fail("nothing to throw");
        }
        if (_small)
        {
            if (Reach(small.GlobalPosition, Me.Radius + small.Radius + 0.4f)) Game.Strength.BotHoldSmall(true);
        }
        else if (Reach(_stone.GlobalPosition, _stone.Size / 2 + Me.Radius + 0.2f, height: 2.6f)) Game.Carry.BotGrab(Me, _stone);
        return Stuck ? Fail(_small ? "cannot get to Small" : $"cannot get to {_stone.Name}") : TaskStatus.Working;
    }

    private bool Holding() => _small ? Game.Roster[FairyType.Small].HeldBy == Me : Me.Carrying == _stone && _stone is { IsLifted: true };

    /// <summary>A stone she can lift alone, not already holding a plate down.</summary>
    private HeavyObject FreeStone()
    {
        var plates = Game.Levels.Current.FindChildren("*", nameof(PressurePlate), true, false).OfType<PressurePlate>().ToList();
        return Game.Carry.Objects
            .Where(o => o.Weight <= Me.Stats.Strength && o.Carriers.Count == 0 && Mathf.Abs(o.GlobalPosition.Y - Me.GlobalPosition.Y) < 2.5f)
            .Where(o => !o.Thrown || o.Velocity.Length() < 0.5f) // a thrown stone wedged somewhere is at rest
            .Where(o => !plates.Any(p => p.GlobalPosition.DistanceTo(o.GlobalPosition) < 1.6f))
            .Where(o => o.GlobalPosition.DistanceTo(Me.GlobalPosition) < 20f)
            .OrderBy(o => o.GlobalPosition.DistanceTo(Me.GlobalPosition))
            .FirstOrDefault();
    }

    private TaskStatus Approach()
    {
        if (!Holding()) { _phase = Phase.Fetch; return TaskStatus.Working; }
        var flat = Aim - Me.GlobalPosition;
        flat.Y = 0;
        if (_backOff > 0)
        {
            _backOff -= (float)Me.GetPhysicsProcessDeltaTime();
            var side = Vector3.Up.Cross(flat).Normalized() * (_blocks % 2 == 0 ? 1f : -1f);
            Reach(Me.GlobalPosition + side * 2.5f - flat.Normalized(), 0.2f, height: 20f);
            return TaskStatus.Working;
        }
        bool inRange = flat.Length() < FarthestRange && flat.Length() > 3f && Ballistics.Solve(ProjectilePosition(), Aim) != null;
        // Walk toward a comfortable distance; take the throw from where she stands if she can get no closer
        if (inRange && flat.Length() < BestRange + 2f || inRange && Stuck)
        {
            _phase = Phase.Charge;
            _timer = 0;
            return TaskStatus.Working;
        }
        var stand = Aim - flat.Normalized() * BestRange;
        stand.Y = Me.GlobalPosition.Y;
        Reach(stand, 1f, height: 20f);
        return Stuck && !inRange ? Fail("cannot get in range") : TaskStatus.Working;
    }

    private TaskStatus Charge(float dt)
    {
        if (!Holding()) { _phase = Phase.Fetch; return TaskStatus.Working; }
        StandFacing(Aim);
        _timer += dt;
        // Charge a moment, with the stone up in her arms (thrown off the ground it would not fly)
        bool up = _small || _stone.GlobalPosition.Y > Me.GlobalPosition.Y + _stone.Size / 2 + 0.2f;
        if (_timer < ChargeSeconds || !up) return TaskStatus.Working;
        var velocity = Ballistics.Solve(ProjectilePosition(), Aim);
        if (velocity == null) { _phase = Phase.Approach; return TaskStatus.Working; }
        if (_blocks < MaxBlocks && LaunchBlocked(velocity.Value))
        {
            // Something right in the way (another stone, a friend): step aside and throw from there
            _blocks++;
            _backOff = BackOffSeconds;
            _phase = Phase.Approach;
            ResetProgress();
            return TaskStatus.Working;
        }
        Game.Strength.BotThrow(Ballistics.WithError(velocity.Value, AimError, _rng));
        _attempts++;
        _phase = Phase.Watch;
        _timer = 0;
        return TaskStatus.Working;
    }

    private TaskStatus Watch(float dt)
    {
        Me.Intent.Goal = null;
        _timer += dt;
        if (Target.IsDone) return TaskStatus.Done;
        if (_timer < WatchSeconds) return TaskStatus.Working;
        // Missed: steadier next time
        JustMissed = true;
        AimError *= 0.5f;
        if (_attempts >= MaxAttempts) return Fail("missed too often");
        _phase = Phase.Fetch;
        _stone = null;
        _small = false;
        ResetProgress();
        return TaskStatus.Working;
    }

    /// <summary>Whether the first stretch of the throw runs into something.</summary>
    private bool LaunchBlocked(Vector3 velocity)
    {
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = _small ? 0.25f : _stone.Size * 0.45f },
            Transform = new Transform3D(Basis.Identity, ProjectilePosition() + (_small ? Vector3.Up * 0.3f : Vector3.Zero)),
            Motion = velocity.Normalized() * 1.5f,
            Exclude = new Godot.Collections.Array<Rid> { Me.GetRid() },
        };
        if (!_small) query.Exclude.Add(_stone.GetRid());
        else query.Exclude.Add(Game.Roster[FairyType.Small].GetRid());
        var result = Me.GetWorld3D().DirectSpaceState.CastMotion(query);
        return result.Length > 0 && result[0] < 1f;
    }

    private Vector3 ProjectilePosition() => _small
        ? Me.GlobalPosition + Vector3.Up * (Me.BodyHeight + 0.1f)
        : _stone.GlobalPosition;

    public override void Stop()
    {
        if (Me.Carrying != null) Game.Carry.BotGrab(Me, null);
        if (Game.Roster[FairyType.Small].HeldBy == Me) Game.Strength.BotHoldSmall(false);
        Director.Release(Game.Roster[FairyType.Small], Me);
    }
}
