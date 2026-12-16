using Godot;
using System.Linq;

namespace CoopWalk.Fairies;

/// <summary>
/// The magic button of one fairy, run where she is simulated: Swift and Lantern channel it (it drains
/// energy while held), Small presses it to mount or leave an animal. Heavy uses it through the
/// carry and strength systems.
/// </summary>
public sealed class FairyMagic
{
    // Swift drains slowly, so a branch lasts long enough for the group to cross
    private const float SwiftDrainPerSecond = 0.2f;
    private const float LanternDrainPerSecond = 0.5f;
    private const float ParkedDrainPerSecond = 0.15f;
    private const float MountReach = 1.8f;

    private bool _exhausted;

    /// <summary>Index of the animal close enough to ride (same order on every peer), or -1.</summary>
    public static int MountInReach(FairyCharacter f)
    {
        var mounts = f.GetTree().GetNodesInGroup(AnimalMount.Group).OfType<AnimalMount>().ToList();
        return mounts.FindIndex(m => m.CanRide && m.GlobalPosition.DistanceTo(f.GlobalPosition) < MountReach);
    }

    /// <summary>Whether a sleeping animal is close by (it needs light to wake up).</summary>
    public static bool SleeperInReach(FairyCharacter f) =>
        f.GetTree().GetNodesInGroup(AnimalMount.Group).OfType<AnimalMount>()
            .Any(m => m.Asleep && m.GlobalPosition.DistanceTo(f.GlobalPosition) < MountReach * 2);

    /// <summary>Applies the button (players) or keeps the parked state (bots).</summary>
    public void Step(FairyCharacter f, bool local, float dt)
    {
        if (f.Fairy == FairyType.Small) StepMount(f, local);
        else if (f.HasChanneledMagic) StepChannel(f, local, dt);
    }

    /// <summary>Magic mounts and leaves; held Throw while riding shoots the frog's tongue (MagicActive + aim).
    /// A bot keeps her tongue as her player left it, so she can hold a bridge for the others.</summary>
    private static void StepMount(FairyCharacter f, bool local)
    {
        if (!local) return;
        bool free = f.HeldBy == null && !f.Launched;
        f.MagicActive = free && f.Riding >= 0 && (f.Controls?.Held(GameAction.Throw) ?? false);
        if (f.MagicActive) f.MagicAim = f.Rig?.AimPoint ?? f.GlobalPosition;
        if (!free || !(f.Controls?.Consume(GameAction.Magic) ?? false)) return;
        int next = f.Riding >= 0 ? -1 : MountInReach(f);
        if (next == f.Riding) return;
        f.Riding = next;
        f.MagicActive = false;
        GD.Print(next >= 0 ? "Small rides the animal" : "Small gets off");
    }

    // Running out of energy locks the magic until the button is released, so it doesn't flicker
    private void StepChannel(FairyCharacter f, bool local, float dt)
    {
        if (local)
        {
            bool held = f.Controls?.Held(GameAction.Magic) ?? false;
            if (!held) _exhausted = false;
            f.MagicActive = held && !_exhausted && f.Energy > 0;
            if (!f.MagicActive) return;
            float drain = f.Fairy == FairyType.Swift ? SwiftDrainPerSecond : LanternDrainPerSecond;
            f.Energy = Mathf.Max(0, f.Energy - drain * dt);
            f.MagicAim = f.Rig?.AimPoint ?? f.GlobalPosition;
            if (f.Energy <= 0) _exhausted = true;
        }
        else if (f.MagicActive)
        {
            // A bot keeps her parked magic on, but it slowly runs out
            f.Energy = Mathf.Max(0, f.Energy - ParkedDrainPerSecond * dt);
            if (f.Energy > 0) return;
            f.MagicActive = false;
            GD.Print($"{f.Stats.DisplayName}'s parked magic ran out");
        }
    }
}
