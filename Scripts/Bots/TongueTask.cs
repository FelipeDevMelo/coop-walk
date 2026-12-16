using Godot;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// Small catches something with the frog's tongue: she gets on the saddled frog (if it is awake),
/// stands where she can reach the knot, sticks the tongue on it and reels it in. A bridge she then
/// holds up until it is locked; a gourd she just tips over once, to see what happens.
/// </summary>
public sealed class TongueTask : BotTask
{
    private const float GourdSeconds = 1.6f;
    private float _reeled;

    public TongueTask(Affordance target) : base(target) { }

    public override string Describe => $"catches the {Target.Label} with the frog's tongue";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        var target = (TongueTarget)Target.Element;
        if (Target.IsDone)
        {
            Stop();
            return TaskStatus.Done;
        }
        if (Me.Riding < 0)
        {
            Me.MagicActive = Me.Reeling = false;
            var frog = Me.GetTree().GetNodesInGroup(AnimalMount.Group).OfType<AnimalMount>()
                .Where(m => m.Saddled).OrderBy(m => m.GlobalPosition.DistanceTo(Me.GlobalPosition)).FirstOrDefault();
            if (frog == null) return Fail("no frog to ride");
            if (frog.Asleep) return Fail("the frog is asleep");
            if (Reach(frog.GlobalPosition, 0.9f) && FairyMagic.MountInReach(Me) is int mount and >= 0)
            {
                Me.Riding = mount;
                ResetProgress();
                GD.Print($"{Me.Stats.DisplayName} rides the animal");
            }
            return Stuck ? Fail("cannot get to the frog") : TaskStatus.Working;
        }
        if (!Me.MagicActive)
        {
            var spot = Target.Spot;
            bool there = Reach(spot, 1.2f, height: 3f) || Me.GlobalPosition.DistanceTo(target.GrabPoint) < TongueTarget.Range - 3f &&
                         Target.SpotAt == null;
            if (!there) return Stuck ? Fail("cannot get there") : TaskStatus.Working;
        }
        StandFacing(target.GrabPoint);
        Me.MagicAim = target.GrabPoint;
        Me.MagicActive = true;
        if (target is SwingBridge bridge)
        {
            Me.Reeling = bridge.Drop > 0.002f;
            return TaskStatus.Holding;
        }
        Me.Reeling = true;
        _reeled += dt;
        if (_reeled < GourdSeconds) return TaskStatus.Working;
        Stop();
        return TaskStatus.Done;
    }

    public override void Stop() => Me.MagicActive = Me.Reeling = false;
}
