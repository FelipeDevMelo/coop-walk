using Godot;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// Walk onto an element and stay there: a plate (any fairy), the caged flower (Small, through its
/// low gap). Flyers fly up to a plate above them; the others give up when they cannot get closer.
/// </summary>
public sealed class StandOnTask : BotTask
{
    public StandOnTask(Affordance target) : base(target) { }

    public override string Describe => $"stands on the {Target.Label}";

    private Vector3? _entry;
    private bool _perched;
    private bool _needsPerch;
    private Vector3? _perch;

    /// <summary>How high one flight takes her (jump plus flight, a little to spare).</summary>
    private float FlightReach => Me.Stats.MaxFlyHeight + 0.2f;

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        Me.Intent.Straight = false;
        var spot = Target.Spot;
        // Once in the air she keeps flying until she is over the spot
        bool fly = CanFly && (spot.Y > Me.GlobalPosition.Y + 0.8f || !Me.IsOnFloor() && spot.Y > Me.GlobalPosition.Y - 1f);
        // The flower sits in a cage: find its low opening first, then walk in
        bool flower = Target.Element is FlowerSwitch;
        if (flower)
        {
            if (Target.IsDone) return TaskStatus.Done;
            _entry ??= Opening(spot);
            if (_entry is { } entry && entry != spot &&
                (Me.GlobalPosition.DistanceTo(spot) > entry.DistanceTo(spot) + 0.3f || Blocked(Me.GetWorld3D().DirectSpaceState, Me.GlobalPosition + Vector3.Up * 0.4f, spot)))
            {
                if (Reach(entry, 0.3f)) _entry = spot; // in front of the gap: straight in
                return Stuck ? Fail("cannot find the way in") : TaskStatus.Working;
            }
            Me.Intent.Straight = _entry != null;
        }
        // Too high for one flight: land on a perch on the way (a branch, a seed, a clinging Heavy).
        // Decided on the ground, so she does not change her mind halfway up
        if (fly && Me.IsOnFloor() && !_perched)
        {
            bool need = spot.Y - Me.GlobalPosition.Y > FlightReach;
            _perched = _needsPerch && !need; // landed somewhere high enough on the way
            _needsPerch = need;
        }
        if (fly && _needsPerch && !_perched)
        {
            // Chosen on the ground too: in the air she is already above where she looks from
            if (Me.IsOnFloor()) _perch = Director.Oracle.PerchToward(Me.GlobalPosition, spot, FlightReach + 1f, Game.Roster.All);
            if (_perch == null) return Stuck ? Fail("too high") : TaskStatus.Working;
            if (Reach(_perch.Value, 0.5f, fly: true, height: 0.6f) && Me.IsOnFloor() && Me.GlobalPosition.Y > _perch.Value.Y - 0.5f)
            {
                _perched = true;
                ResetProgress();
            }
            return Stuck ? Fail("cannot reach the perch") : TaskStatus.Working;
        }
        bool there = Reach(spot, flower ? 0.2f : 0.35f, fly);
        Me.Intent.TakeOffHere = _perched;
        if (there)
        {
            Me.Intent.StopDistance = 0.8f; // stay put on the plate, no shuffling
            Me.Intent.MayFly = false;
            return flower ? TaskStatus.Working : TaskStatus.Holding;
        }
        return Stuck ? Fail("cannot get there") : TaskStatus.Working;
    }

    /// <summary>
    /// A point outside the element from which a low line reaches it unblocked (the gap only Small
    /// fits through), nearest to her; null when it is open all around.
    /// </summary>
    private Vector3? Opening(Vector3 spot)
    {
        var space = Me.GetWorld3D().DirectSpaceState;
        // The floor there: hers, or when the element is on another level, the one just under it
        float floor = Mathf.Abs(spot.Y - Me.GlobalPosition.Y) < 1.2f ? Me.GlobalPosition.Y : spot.Y - 0.6f;
        var low = spot with { Y = floor + 0.4f };
        Vector3? best = null;
        int open = 0;
        for (int i = 0; i < 8; i++)
        {
            var along = Vector3.Forward.Rotated(Vector3.Up, Mathf.Tau * i / 8);
            var origin = low + along * 2.5f;
            // Three lines as wide as her body: a gap she can squeeze through, not a crack
            var side = Vector3.Up.Cross(along) * (Me.Radius + 0.05f);
            if (new[] { Vector3.Zero, side, -side }.Any(o => Blocked(space, origin + o, low + o))) continue;
            open++;
            var stand = origin with { Y = floor };
            if (best == null || stand.DistanceTo(Me.GlobalPosition) < best.Value.DistanceTo(Me.GlobalPosition)) best = stand;
        }
        return open == 8 ? null : best;
    }

    private bool Blocked(PhysicsDirectSpaceState3D space, Vector3 from, Vector3 to)
    {
        using var query = PhysicsRayQueryParameters3D.Create(from, to);
        query.Exclude = new Godot.Collections.Array<Rid> { Me.GetRid() };
        return space.IntersectRay(query).Count > 0;
    }
}
