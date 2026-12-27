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

    /// <summary>Applies the button (players) or keeps the parked state (bots).</summary>
    public void Step(FairyCharacter f, bool local, float dt)
    {
        if (f.Fairy == FairyType.Small) StepMount(f, local, dt);
        else if (f.HasChanneledMagic) StepChannel(f, local, dt);
    }

    /// <summary>
    /// Magic mounts and leaves. On the frog, Throw shoots the tongue at the crosshair; if it lands on
    /// something it can catch it sticks (MagicActive, MagicAim); held Grab, or walking away from it, reels it
    /// in (Reeling). Throw again lets go. A bot keeps her tongue as her player left it, so she can hold a bridge.
    /// </summary>
    private void StepMount(FairyCharacter f, bool local, float dt)
    {
        if (!local) return;
        bool free = f.HeldBy == null && !f.Launched;
        if (free && f.Riding >= 0) StepTongue(f, dt);
        else DropTongue(f);
        if (!free || !(f.Controls?.Consume(GameAction.Magic) ?? false)) return;
        int next = f.Riding >= 0 ? -1 : MountInReach(f);
        if (next == f.Riding) return;
        f.Riding = next;
        DropTongue(f);
        GD.Print(next >= 0 ? "Small rides the animal" : "Small gets off");
    }

    /// <summary>Local only: the tongue's tip while it flies out or snaps back (it is not stuck yet).</summary>
    public Vector3? TongueTip { get; private set; }
    /// <summary>0..1 of the way to <see cref="TongueTip"/>.</summary>
    public float TongueReach { get; private set; }

    private const float TongueSeconds = 0.2f;
    private float _shot;    // > 0 while flying out
    private float _back;    // > 0 while snapping back after a miss
    private TongueTarget _caught; // what it lands on, or null for a miss

    private void StepTongue(FairyCharacter f, float dt)
    {
        var c = f.Controls;
        if (f.MagicActive)
        {
            if (_caught is { Gone: true })
            {
                DropTongue(f);
                return;
            }
            f.Reeling = (c?.Held(GameAction.Grab) ?? false) || Tugs(f);
            if (c?.Consume(GameAction.Throw) ?? false)
            {
                DropTongue(f);
                GD.Print("Small lets go with the tongue");
            }
            return;
        }
        if (_shot > 0)
        {
            _shot -= dt;
            TongueReach = 1f - Mathf.Max(_shot, 0) / TongueSeconds;
            if (_shot > 0) return;
            if (_caught != null)
            {
                f.MagicAim = TongueTip.Value;
                f.MagicActive = true;
                TongueTip = null;
                GD.Print("The tongue sticks");
            }
            else _back = TongueSeconds;
            return;
        }
        if (_back > 0)
        {
            _back -= dt;
            TongueReach = Mathf.Max(_back, 0) / TongueSeconds;
            if (_back <= 0) TongueTip = null;
            return;
        }
        if (!(c?.Consume(GameAction.Throw) ?? false)) return;
        var mouth = f.GlobalPosition + Vector3.Up * 0.8f;
        var aim = f.Rig?.AimPoint ?? f.GlobalPosition + f.Forward * 5;
        TongueTip = mouth + (aim - mouth).LimitLength(TongueTarget.Range);
        _caught = TongueTarget.Catching(f, TongueTip.Value);
        _shot = TongueSeconds;
        TongueReach = 0;
    }

    private const float TugSpeed = 0.25f; // of her riding speed

    /// <summary>Whether the player steers the frog away from what its tongue holds.</summary>
    private static bool Tugs(FairyCharacter f) => f.Steering() is var way && way != Vector3.Zero && AwayFrom(f).Dot(way.Normalized()) > 0.4f;

    private static Vector3 AwayFrom(FairyCharacter f)
    {
        var away = f.GlobalPosition - f.MagicAim;
        return new Vector3(away.X, 0, away.Z).Normalized();
    }

    /// <summary>With its tongue stuck the frog walks, slowly when it pulls and never farther than the tongue reaches.</summary>
    public static Vector3 OnTongue(FairyCharacter f, Vector3 way)
    {
        float out_ = AwayFrom(f).Dot(way);
        if (out_ > 0 && f.GlobalPosition.DistanceTo(f.MagicAim) > TongueTarget.Range) way -= AwayFrom(f) * out_;
        return way * (f.Reeling ? TugSpeed : 0.6f);
    }

    private void DropTongue(FairyCharacter f)
    {
        f.MagicActive = f.Reeling = false;
        _shot = _back = 0;
        _caught = null;
        TongueTip = null;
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
