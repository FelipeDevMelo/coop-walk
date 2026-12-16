using Godot;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// Hold the flower magic on an element: Swift grows a seed or a branch (standing still within her
/// range), Lantern lights hidden platforms, clues and chests (she can walk onto what she reveals).
/// When her energy runs out she lets go, recharges and starts again.
/// </summary>
public sealed class ChannelTask : BotTask
{
    // Swift casts from up to 15 m: stand comfortably inside it
    private const float SwiftRange = 9f;
    // Lantern reveals within 10 m of a platform's edge: get well inside, or onto it
    private const float LanternRange = 1.2f;
    private const float RestartEnergy = 0.8f; // fraction of her bar before she tries again

    private bool _resting;

    public ChannelTask(Affordance target) : base(target) { }

    public override string Describe => Me.Fairy == FairyType.Swift ? $"grows the {Target.Label}" : $"lights the {Target.Label}";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        var at = AimPoint();
        float range = Me.Fairy == FairyType.Swift ? SwiftRange : Target.Element is HiddenPlatform ? LanternRange : 5f;
        bool close = Reach(at, range, height: Me.Fairy == FairyType.Swift ? 12f : 2.5f);
        if (!close)
        {
            // Lantern lights the way while she walks up to the platform's edge
            Me.MagicActive = Me.Fairy == FairyType.Lantern && Me.GlobalPosition.DistanceTo(at) < 9f && Me.Energy > 0.1f;
            if (Stuck && !Me.MagicActive) return Fail("cannot get close enough");
            if (!Stuck) return TaskStatus.Working;
        }
        if (Me.Fairy == FairyType.Swift) StandFacing(at);
        else Me.Intent.LookAt = at;

        if (_resting)
        {
            Me.MagicActive = false;
            if (Me.Energy >= Me.Stats.MaxEnergy * RestartEnergy) _resting = false;
            return TaskStatus.Holding;
        }
        if (Me.Energy <= 0.05f)
        {
            _resting = true;
            return TaskStatus.Holding;
        }
        // A friend is on her way to ride this seed up: wait for her to step on before growing it
        if (Target.Element is GrowPlant seed && Director.Minds.Any(m => m.Task is RideLiftTask { OnPad: false } r && r.Seed == seed))
        {
            Me.MagicActive = false;
            return TaskStatus.Holding;
        }
        Me.MagicActive = true;
        Me.MagicAim = at;
        if (Target.IsDone) return TaskStatus.Done; // a chest stays found
        return TaskStatus.Holding;
    }

    /// <summary>Where to point the magic: the mark itself, or the near edge of a platform.</summary>
    private Vector3 AimPoint() => Target.Element is HiddenPlatform h
        ? h.ClosestPointTo(Me.GlobalPosition)
        : Target.Element.GlobalPosition;

    public override void Stop() => Me.MagicActive = false;
}
