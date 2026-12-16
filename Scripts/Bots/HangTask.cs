using Godot;

namespace CoopWalk.Bots;

/// <summary>Heavy walks to a rope and hangs on it, pulling it down, until the mind lets go.</summary>
public sealed class HangTask : BotTask
{
    public HangTask(Affordance target) : base(target) { }

    public override string Describe => "hangs on the rope";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        if (Me.Hanging)
        {
            Me.Intent.Goal = null;
            return TaskStatus.Holding;
        }
        if (Me.Carrying != null) Director.Game.Carry.BotGrab(Me, null);
        if (Reach(Target.Element.GlobalPosition, 0.5f))
        {
            Me.Intent.Hang = true;
            Me.Intent.Hold = true;
        }
        return Stuck ? Fail("cannot get to the rope") : TaskStatus.Working;
    }

    public override void Stop()
    {
        Me.Intent.Hang = Me.Intent.Hold = false;
        Me.Hanging = false;
    }
}
