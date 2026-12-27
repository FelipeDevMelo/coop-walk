using Godot;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// Irupe brings the moth to a <see cref="NightFlower"/>. Its light has to be close, and only Ipe's branch leads up
/// there: she waits at its foot until the branch is out (calling Ipe when nobody plays her), flies onto it and
/// shines until the flower is pollinated.
/// </summary>
public sealed class LightFlowerTask : BotTask
{
    private const float BranchReach = 7f;
    private const float RestartEnergy = 0.6f;  // fraction of her bar before she takes off or shines again
    private const float WaitSeconds = 40f;     // on her own idea; asked by a player she keeps waiting
    private const float CallEvery = 2f;

    private GrowBranch _branch;
    private bool _resting, _called;
    private float _waited, _call;

    public LightFlowerTask(Affordance target) : base(target) { }

    public override string Describe => $"brings the moth to the {Target.Label}";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        if (Target.IsDone) return TaskStatus.Done;
        var flower = Target.Element.GlobalPosition;
        _branch ??= Target.Element.GetParent().GetChildren().OfType<GrowBranch>()
            .Where(b => b.GlobalPosition.DistanceTo(flower) < BranchReach).OrderBy(b => b.GlobalPosition.DistanceTo(flower)).FirstOrDefault();
        if (_branch == null) return Fail("no branch leads there");

        if (Me.Energy <= 0.05f) _resting = true;
        else if (Me.Energy >= Me.Stats.MaxEnergy * RestartEnergy) _resting = false;

        var tip = _branch.GlobalTransform * new Vector3(0, _branch.Size.Y / 2, _branch.Size.Z * 0.6f);
        if (_branch.Solid && Me.IsOnFloor() && Me.GlobalPosition.Y > tip.Y - 0.5f && Me.GlobalPosition.DistanceTo(tip) < 1.2f)
        {
            StandFacing(flower);
            ResetProgress();
            Me.MagicAim = flower;
            Me.MagicActive = !_resting;
            return TaskStatus.Holding;
        }

        Me.MagicActive = false;
        if (_branch.Solid && (!Me.IsOnFloor() || !_resting))
        {
            _waited = 0;
            Reach(tip, 0.3f, fly: true, height: 0.6f);
            return Stuck ? Fail("cannot get onto the branch") : TaskStatus.Working;
        }
        // Clear of the branch, so that she does not bump into it from below
        var foot = _branch.GlobalTransform * new Vector3(0, 0, _branch.Size.Z + 1.8f);
        bool there = Reach(foot with { Y = Me.GlobalPosition.Y }, 0.8f);
        if (!there) return Stuck ? Fail("cannot get there") : TaskStatus.Working;
        ResetProgress();
        Me.Intent.LookAt = flower;
        if (!_branch.Solid)
        {
            CallSwift(dt);
            if ((_waited += dt) > WaitSeconds && !Commanded) return Fail("no branch grows");
        }
        return TaskStatus.Holding;
    }

    private void CallSwift(float dt)
    {
        if ((_call -= dt) > 0) return;
        _call = CallEvery;
        var mark = Director.Oracle.All.FirstOrDefault(a => a.Element == _branch);
        if (mark != null && Director.CallPartner(FairyType.Swift, mark, Me, Commanded)) _called = true;
    }

    public override void Stop()
    {
        Me.MagicActive = false;
        if (_called) Director.Dismiss(FairyType.Swift, _branch);
    }
}
