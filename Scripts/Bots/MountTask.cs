namespace CoopWalk.Bots;

/// <summary>Small walks up to an animal, talks to it and rides it (a mounted bot follows as before).</summary>
public sealed class MountTask : BotTask
{
    public MountTask(Affordance target) : base(target) { }

    public override string Describe => $"rides the {Target.Label}";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        if (Me.Riding >= 0) return TaskStatus.Done;
        if (Reach(Target.Element.GlobalPosition, 0.9f))
        {
            int mount = FairyMagic.MountInReach(Me);
            if (mount >= 0)
            {
                Me.Riding = mount;
                Godot.GD.Print($"{Me.Stats.DisplayName} rides the animal");
            }
        }
        return Stuck ? Fail("cannot get to the animal") : TaskStatus.Working;
    }
}
