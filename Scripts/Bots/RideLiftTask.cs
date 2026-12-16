using Godot;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// Something out of everyone's reach with one of Swift's seeds at its foot (the coin chest on its
/// pillar): a friend steps onto the seed's pad, waits while Swift grows it, and steps off at the top.
/// </summary>
public sealed class RideLiftTask : BotTask
{
    private const float SeedReach = 8f;
    private GrowPlant _seed;

    /// <summary>Standing on the seed's pad (Swift waits for this before she grows it).</summary>
    public bool OnPad { get; private set; }

    /// <summary>The seed she wants to ride, once chosen.</summary>
    public GrowPlant Seed => _seed;

    public RideLiftTask(Affordance target) : base(target) { }

    public override string Describe => $"rides Ipe's seed up to the {Target.Label}";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        var goal = Target.Element.GlobalPosition;
        if (Target.IsDone) return HopDown(goal);
        _seed ??= Target.Element.GetParent().FindChildren("*", "", true, false).OfType<GrowPlant>()
                      .Where(p => new Vector2(p.GlobalPosition.X - goal.X, p.GlobalPosition.Z - goal.Z).Length() < SeedReach)
                      .OrderBy(p => p.GlobalPosition.DistanceTo(goal)).FirstOrDefault();
        if (_seed == null) return Fail("no seed to ride");

        if (Me.GlobalPosition.Y > goal.Y - 0.6f)
        {
            // Up on the pillar: walk over to it
            Reach(goal, 0.3f, height: 2f);
            return TaskStatus.Working;
        }
        var pad = _seed.GlobalPosition + Vector3.Up * (_seed.Height + 0.2f);
        var onPad = Me.GlobalPosition - pad;
        bool riding = OnPad = new Vector2(onPad.X, onPad.Z).Length() < 0.9f && Mathf.Abs(onPad.Y) < 0.8f;
        if (riding && pad.Y >= goal.Y - 0.3f)
        {
            // At the top: step across to it
            Reach(goal, 0.3f, height: 2f);
            return TaskStatus.Working;
        }
        if (riding)
        {
            // Waiting for the lift: stand still on the pad
            StandFacing(goal);
            ResetProgress();
            return TaskStatus.Holding;
        }
        if (_seed.Height > 0.6f && Me.GlobalPosition.Y < pad.Y - 1f)
        {
            // The pad is already up: wait at its foot for it to come back down
            var away = _seed.GlobalPosition - goal;
            Reach(_seed.GlobalPosition + new Vector3(away.X, 0, away.Z).Normalized() * 2.5f, 0.6f);
            ResetProgress();
            return TaskStatus.Holding;
        }
        Reach(pad, 0.3f, height: 1f);
        return Stuck ? Fail("cannot get onto the seed") : TaskStatus.Working;
    }

    /// <summary>The chest is open: hop back down off the pillar, on the seed's side, to rejoin the group.</summary>
    private TaskStatus HopDown(Vector3 goal)
    {
        if (_seed == null || Me.GlobalPosition.Y < _seed.GlobalPosition.Y + 1.5f) return TaskStatus.Done;
        var away = _seed.GlobalPosition - goal;
        Me.Intent.Goal = _seed.GlobalPosition + new Vector3(away.X, 0, away.Z).Normalized() * 3f;
        Me.Intent.StopDistance = 0.3f;
        Me.Intent.MayDrop = true;
        return Age > 40f ? Fail("cannot get down") : TaskStatus.Working;
    }
}
