using Godot;

namespace CoopWalk.Bots;

/// <summary>
/// A friend is pulling at something too heavy for her: grab it too, then walk along with her
/// while she carries it. Ends when she lets go.
/// </summary>
public sealed class HelpCarryTask : BotTask
{
    private readonly HeavyObject _object;

    public HeavyObject Object => _object;
    private readonly FairyCharacter _friend;

    public HelpCarryTask(HeavyObject heavy, FairyCharacter friend) : base(null)
    {
        _object = heavy;
        _friend = friend;
    }

    public override string Describe => $"helps {_friend.Stats.DisplayName} carry the {_object.DisplayName.ToLowerInvariant()}";

    protected override TaskStatus Run(float dt)
    {
        if (_friend.Carrying != _object) return TaskStatus.Done;
        if (Me.Carrying == _object)
        {
            // Walk along with the friend (the follow steering keeps room for the object)
            Me.Intent.Goal = null;
            Me.FollowTarget = _friend;
            return TaskStatus.Holding;
        }
        Me.FollowTarget = null;
        if (Reach(_object.GlobalPosition, _object.Size / 2 + Me.Radius + 0.6f, height: 2f)) Game.Carry.BotGrab(Me, _object);
        return Stuck ? Fail("cannot get to it") : TaskStatus.Working;
    }

    public override void Stop()
    {
        if (Me.Carrying != null) Game.Carry.BotGrab(Me, null);
    }
}
