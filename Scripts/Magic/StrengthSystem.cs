using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Magic;

/// <summary>
/// The Heavy fairy's shared-world abilities: picking up the Small fairy, the charged throw (of her or
/// of an object), ropes and breakable jars. Clinging and hanging are her own movement
/// (<see cref="FairySpecialMoves"/>). Players send requests; the host validates and broadcasts.
/// </summary>
public partial class StrengthSystem : Node
{
    private const float ChargeSeconds = 1.2f;
    private const float MinThrowSpeed = 10f;
    private const float MaxThrowSpeed = 24f;
    // The throw follows the camera, lofted above it: looking level throws up at this angle
    private const float LoftDegrees = 35f;
    private const float MinElevationDegrees = -10f;
    private const float MaxElevationDegrees = 70f;
    private const float PickupReach = 1.0f; // beyond touching

    public Game Game { get; set; }

    private readonly List<PullRope> _ropes = new();
    private readonly List<IBreakable> _breakables = new();
    private bool _holdingSmall;
    private float _charge; // local player's throw charge, 0 = not charging

    /// <summary>The local Heavy player's throw charge, 0..1 (0 when not charging). Drives her wind-up pose.</summary>
    public float Charge => _charge;
    private bool _wasGrabHeld;

    private FairyCharacter Heavy => Game.Roster[FairyType.Heavy];
    private FairyCharacter Small => Game.Roster[FairyType.Small];

    /// <summary>Called by the level manager when a level loads.</summary>
    public void SetTargets(IEnumerable<PullRope> ropes, IEnumerable<IBreakable> breakables)
    {
        _ropes.Clear();
        _ropes.AddRange(ropes);
        _breakables.Clear();
        _breakables.AddRange(breakables);
        ApplyHold(false);
        _charge = 0;
    }

    /// <summary>Host: bring a joining peer up to date.</summary>
    public void SendStateTo(long peer) => RpcId(peer, nameof(SyncHold), _holdingSmall);

    /// <summary><paramref name="look"/> is the camera's view direction: aim higher to throw higher.</summary>
    public static Vector3 ThrowVelocity(Vector3 look, float charge)
    {
        var flat = new Vector3(look.X, 0, look.Z).Normalized();
        float pitch = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(look.Normalized().Y, -1f, 1f)));
        float angle = Mathf.DegToRad(Mathf.Clamp(pitch + LoftDegrees, MinElevationDegrees, MaxElevationDegrees));
        float speed = Mathf.Lerp(MinThrowSpeed, MaxThrowSpeed, Mathf.Clamp(charge, 0f, 1f));
        return (flat * Mathf.Cos(angle) + Vector3.Up * Mathf.Sin(angle)) * speed;
    }

    // ---------------------------------------------------------------- local input

    public void HandleSlotInput(LocalSlot slot, float dt)
    {
        var me = slot.Rig.Target;
        if (me == null) return;
        var c = slot.Controls;

        // A held Small fairy wriggles free by jumping
        if (me.Fairy == FairyType.Small && me.HeldBy != null && c.Consume(GameAction.Jump)) AskEscape(slot.Id);
        if (me.Fairy != FairyType.Heavy) return;

        bool grabHeld = c.Held(GameAction.Grab) || c.Held(GameAction.Magic);
        bool grabPressed = grabHeld && !_wasGrabHeld;
        _wasGrabHeld = grabHeld;

        if (grabPressed && !_holdingSmall && CanPickUp(me)) AskHold(slot.Id, true);
        else if (!grabHeld && _holdingSmall)
        {
            AskHold(slot.Id, false);
            _charge = 0;
        }

        if (!CanThrow(me)) _charge = 0;
        else if (c.Held(GameAction.Throw))
        {
            _charge = Mathf.Min(1f, _charge + dt / ChargeSeconds);
            me.FaceDirection(slot.Rig.LookDirection);
        }
        else if (_charge > 0)
        {
            AskThrow(slot.Id, _charge, slot.Rig.LookDirection);
            _charge = 0;
        }
    }

    /// <summary>HUD hint for the local fairy, or null when this system has nothing to say.</summary>
    public string HintFor(FairyCharacter me)
    {
        if (me.Fairy == FairyType.Small) return me.HeldBy != null ? Loc.T("Heavy is holding you. {0}: wriggle free", Bindings.Hint(InputSetup.Jump)) : null;
        if (me.Fairy != FairyType.Heavy) return null;
        if (_charge > 0) return Loc.T("Charging throw: {0:0}%. Release {1} to throw", _charge * 100, Bindings.Hint(InputSetup.Throw));
        if (CanThrow(me)) return Loc.T("Hold {0}: charge a throw", Bindings.Hint(InputSetup.Throw));
        if (me.Hanging) return Loc.T("Hanging: release to drop");
        if (me.Clinging) return Loc.T("Clinging: move to creep, release to drop");
        if (me.Carrying != null) return null;
        if (FairySpecialMoves.RopeInReach(me) != null) return Loc.T("Hold {0}: hang on the rope", Bindings.Hint(InputSetup.Magic));
        if (CanPickUp(me)) return Loc.T("Hold {0}: pick up Small", Bindings.Hint(InputSetup.Grab));
        if (FairySpecialMoves.FacesSlipperyWall(me)) return Loc.T("Your spines are still too short to hold on here");
        return FairySpecialMoves.FacesClingSurface(me) ? Loc.T("Hold {0}: cling with your spines", Bindings.Hint(InputSetup.Magic)) : null;
    }

    public bool CanThrow(FairyCharacter heavy) =>
        heavy.Fairy == FairyType.Heavy &&
        (_holdingSmall || heavy.Carrying is { IsLifted: true } o && o.Carriers.Count == 1);

    private bool CanPickUp(FairyCharacter heavy) =>
        heavy.Carrying == null && !heavy.Hanging && !heavy.Clinging && !Small.Launched && Small.Riding < 0 &&
        !Game.Carry.HasObjectInReach(heavy) &&
        heavy.GlobalPosition.DistanceTo(Small.GlobalPosition) <= heavy.Radius + Small.Radius + PickupReach;


    private void AskHold(long sender, bool hold)
    {
        if (Game.IsServer) HandleHold(sender, hold);
        else RpcId(1, nameof(RequestHold), PlayerId.SeatOf(sender), hold);
    }

    private void AskThrow(long sender, float charge, Vector3 direction)
    {
        if (Game.IsServer) HandleThrow(sender, charge, direction);
        else RpcId(1, nameof(RequestThrow), PlayerId.SeatOf(sender), charge, direction);
    }

    private void AskEscape(long sender)
    {
        if (Game.IsServer) HandleEscape(sender);
        else RpcId(1, nameof(RequestEscape), PlayerId.SeatOf(sender));
    }

    // ---------------------------------------------------------------- host rules

    private bool IsPlayedBy(long sender, FairyType fairy) =>
        Game.IsServer && Game.Roster.IsControlledBy((int)fairy, sender);

    private void HandleHold(long sender, bool hold)
    {
        if (!IsPlayedBy(sender, FairyType.Heavy) || hold == _holdingSmall) return;
        if (hold && !CanPickUp(Heavy)) return;
        Rpc(nameof(SetHold), hold);
    }

    private void HandleEscape(long sender)
    {
        if (IsPlayedBy(sender, FairyType.Small) && _holdingSmall) Rpc(nameof(SetHold), false);
    }

    private void HandleThrow(long sender, float charge, Vector3 direction)
    {
        if (!IsPlayedBy(sender, FairyType.Heavy) || !CanThrow(Heavy) || !direction.IsFinite()) return;
        var velocity = ThrowVelocity(direction, charge);
        if (_holdingSmall)
        {
            Rpc(nameof(SetHold), false);
            Rpc(nameof(SetThrown), velocity);
        }
        else
        {
            var thrown = Heavy.Carrying;
            Game.Carry.Release(FairyType.Heavy);
            thrown.Launch(velocity, Heavy);
            GD.Print($"Heavy throws {thrown.DisplayName}");
        }
    }

    /// <summary>Host: a bot Heavy picks up (or puts down) Small, with the same rules as a player.</summary>
    public void BotHoldSmall(bool hold)
    {
        if (!Game.IsServer || !Heavy.IsBot || hold == _holdingSmall) return;
        if (hold && !CanPickUp(Heavy)) return;
        Rpc(nameof(SetHold), hold);
    }

    /// <summary>Host: a bot Heavy throws what she holds with a velocity she worked out herself.</summary>
    public void BotThrow(Vector3 velocity)
    {
        if (!Game.IsServer || !Heavy.IsBot || !CanThrow(Heavy) || !velocity.IsFinite()) return;
        velocity = velocity.LimitLength(MaxThrowSpeed);
        if (_holdingSmall)
        {
            Rpc(nameof(SetHold), false);
            Rpc(nameof(SetThrown), velocity);
            return;
        }
        var thrown = Heavy.Carrying;
        Game.Carry.Release(FairyType.Heavy);
        thrown.Launch(velocity, Heavy);
        GD.Print($"Heavy throws {thrown.DisplayName}");
    }

    /// <summary>Host: ropes follow whoever hangs on them, and thrown things break jars and gourds.</summary>
    public void Simulate(float dt)
    {
        var heavy = Heavy;
        foreach (var rope in _ropes) rope.Step(heavy.Hanging && FairySpecialMoves.CanReach(heavy, rope), dt);

        var small = Small;
        foreach (var target in _breakables.Where(b => !b.Broken))
        {
            bool bySmall = small.Launched && target.IsHitBy(small.GlobalPosition + Vector3.Up * small.BodyHeight / 2, small.Radius);
            var stone = Game.Carry.Objects.FirstOrDefault(o => o.Thrown && target.IsHitBy(o.GlobalPosition, o.Size / 2));
            if (!bySmall && stone == null) continue;
            target.Broken = true;
            if (target.ReturnsStone) stone?.GoHome();
        }
    }

    // ---------------------------------------------------------------- RPCs

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestHold(int seat, bool hold) => HandleHold(PlayerId.OfSender(this, seat), hold);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestThrow(int seat, float charge, Vector3 direction) => HandleThrow(PlayerId.OfSender(this, seat), charge, direction);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestEscape(int seat) => HandleEscape(PlayerId.OfSender(this, seat));

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetHold(bool hold)
    {
        ApplyHold(hold);
        GD.Print(hold ? "Heavy picks up Small" : "Heavy lets go of Small");
    }

    /// <summary>Everyone is told; only the peer simulating Small actually moves her.</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetThrown(Vector3 velocity)
    {
        if (Small.IsMultiplayerAuthority()) Small.Launch(velocity);
        GD.Print("Heavy throws Small");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncHold(bool hold) => ApplyHold(hold);

    private void ApplyHold(bool hold)
    {
        if (_holdingSmall == hold) return;
        _holdingSmall = hold;
        Small.HeldBy = hold ? Heavy : null;
        Heavy.Holding = hold ? Small : null;
        if (hold) Small.AddCollisionExceptionWith(Heavy);
        else Small.RemoveCollisionExceptionWith(Heavy);
    }
}
