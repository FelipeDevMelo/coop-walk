using Godot;

namespace CoopWalk.Bots;

/// <summary>
/// Small sees a plate nobody can walk to and offers herself to the Heavy player: she stands next to
/// her and waits to be picked up and thrown. Ends when the plate is pressed or after a while.
/// </summary>
public sealed class OfferTask : BotTask
{
    private const float PatienceSeconds = 30f;

    private readonly FairyCharacter _heavy;

    public OfferTask(Affordance plate, FairyCharacter heavy) : base(plate) => _heavy = heavy;

    public override string Describe => $"offers to be thrown onto the {Target.Label}";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        if (Target.IsDone) return TaskStatus.Done;
        if (Me.HeldBy != null || Me.Launched) return TaskStatus.Working;
        if (Age > PatienceSeconds) return Fail("nobody threw her");
        if (Reach(_heavy.GlobalPosition, Me.Radius + _heavy.Radius + 0.4f, height: 2f))
        {
            Me.Intent.Goal = null;
            Me.Intent.LookAt = _heavy.GlobalPosition;
        }
        return TaskStatus.Working;
    }
}
