using Godot;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>Heavy carries a stone onto a plate that only a stone presses, and leaves it there.</summary>
public sealed class CarryStoneTask : BotTask
{
    private HeavyObject _stone;

    public CarryStoneTask(Affordance target) : base(target) { }

    public override string Describe => $"carries a stone to the {Target.Label}";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        if (Target.IsDone)
        {
            if (Me.Carrying != null) Game.Carry.BotGrab(Me, null);
            return TaskStatus.Done;
        }
        _stone ??= Game.Carry.Objects
            .Where(o => o.Weight <= Me.Stats.Strength && o.Carriers.Count == 0 && !o.Thrown && o.GlobalPosition.DistanceTo(Me.GlobalPosition) < 20f)
            .Where(o => o.GlobalPosition.DistanceTo(Target.Spot) > 1.6f)
            .OrderBy(o => o.GlobalPosition.DistanceTo(Me.GlobalPosition)).FirstOrDefault();
        if (_stone == null) return Fail("no stone to carry");

        if (Me.Carrying != _stone)
        {
            if (Reach(_stone.GlobalPosition, _stone.Size / 2 + Me.Radius + 0.2f, height: 2.6f)) Game.Carry.BotGrab(Me, _stone);
            return Stuck ? Fail("cannot get there") : TaskStatus.Working;
        }
        // The stone floats in front of her: walk until it is over the plate, then put it down
        var over = _stone.GlobalPosition - Target.Spot;
        if (new Vector2(over.X, over.Z).Length() < 0.6f)
        {
            Game.Carry.BotGrab(Me, null);
            ResetProgress();
            return TaskStatus.Working;
        }
        Reach(Target.Spot, Me.Radius + _stone.Size / 2 + 0.15f);
        return Stuck ? Fail("cannot get there") : TaskStatus.Working;
    }

    public override void Stop()
    {
        if (Me.Carrying != null) Game.Carry.BotGrab(Me, null);
    }
}
