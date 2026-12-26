using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Magic;

/// <summary>
/// Grabbing and carrying heavy objects together (Heavy's flower magic is strength).
/// Any fairy can grab; each adds her strength, and the object lifts once the total reaches its
/// weight. <c>_grabbedBy[i]</c> is the object index fairy i holds, or -1. The host validates grabs
/// and broadcasts them; a carrier who walks too far from a stuck object lets go.
/// A fairy whose player swaps away keeps holding (parked bot).
/// </summary>
public partial class CarrySystem : Node
{
    private const float GrabReach = 1.0f;      // extra distance beyond touching
    private const float GrabBreakSlack = 2.5f; // carriers this far from the object let go

    public Game Game { get; set; }

    private readonly List<HeavyObject> _objects = new();
    private readonly int[] _grabbedBy = Enumerable.Repeat(-1, FairyCatalog.Count).ToArray();

    /// <summary>Called by the level manager when a level loads (same order on every peer).</summary>
    public void SetObjects(IEnumerable<HeavyObject> objects)
    {
        _objects.Clear();
        _objects.AddRange(objects);
        for (int i = 0; i < _grabbedBy.Length; i++) _grabbedBy[i] = -1;
    }

    public IReadOnlyList<HeavyObject> Objects => _objects;

    public bool HasObjectInReach(FairyCharacter f) => NearestObjectInReach(f) >= 0;

    /// <summary>Host: makes a fairy let go (she threw what she was holding).</summary>
    public void Release(FairyType fairy)
    {
        if (_grabbedBy[(int)fairy] >= 0) Rpc(nameof(SetGrab), (int)fairy, -1);
    }

    /// <summary>Host: bring a joining peer up to date (after it has loaded the level).</summary>
    public void SendStateTo(long peer) => RpcId(peer, nameof(SyncGrabs), _grabbedBy.ToArray());

    // ---------------------------------------------------------------- local input

    /// <summary>
    /// Grab is held: pressing grabs the nearest object, releasing lets go. Heavy can also use her
    /// magic button. Only the slot's current fairy is released, so a parked fairy keeps holding.
    /// </summary>
    public void HandleSlotInput(LocalSlot slot)
    {
        var me = slot.Rig.Target;
        if (me == null || me.Riding >= 0) return; // on the frog, Grab reels its tongue in
        int idx = (int)me.Fairy;
        bool isHeavy = me.Fairy == FairyType.Heavy;
        var c = slot.Controls;

        bool pressed = c.Consume(GameAction.Grab) | (isHeavy && c.Consume(GameAction.Magic));
        bool held = c.Held(GameAction.Grab) || (isHeavy && c.Held(GameAction.Magic));

        if (pressed && _grabbedBy[idx] < 0)
        {
            int obj = NearestObjectInReach(me);
            if (obj >= 0) AskToGrab(slot.Id, idx, obj);
        }
        else if (!held && _grabbedBy[idx] >= 0)
        {
            AskToGrab(slot.Id, idx, -1);
        }
    }

    /// <summary>Carry-related hint for the HUD, or null when there is nothing to carry nearby.</summary>
    public string HintFor(FairyCharacter me)
    {
        int idx = (int)me.Fairy;
        if (_grabbedBy[idx] >= 0)
        {
            var o = _objects[_grabbedBy[idx]];
            return o.IsLifted
                ? Loc.T("Carrying {0}. Release to drop it.", o.DisplayName)
                : Loc.T("Too heavy: strength {0}/{1}. Ask for help!", o.Strength, o.Weight);
        }

        int near = NearestObjectInReach(me);
        if (near < 0) return null;
        var obj = _objects[near];
        return me.Fairy == FairyType.Heavy
            ? Loc.T("Hold {0} (or {1}): lift {2} (weight {3}, your strength {4})", Bindings.Hint(InputSetup.Magic), Bindings.Hint(InputSetup.Grab), obj.DisplayName, obj.Weight, me.Stats.Strength)
            : Loc.T("Hold {0}: help carry {1} (+{2} strength, weight {3})", Bindings.Hint(InputSetup.Grab), obj.DisplayName, me.Stats.Strength, obj.Weight);
    }

    private void AskToGrab(long sender, int fairy, int obj)
    {
        if (Game.IsServer) HandleGrab(sender, fairy, obj);
        else RpcId(1, nameof(RequestGrab), PlayerId.SeatOf(sender), fairy, obj);
    }

    private static float ReachOf(FairyCharacter f, HeavyObject o) => o.Size / 2 + f.Radius + GrabReach;

    private int NearestObjectInReach(FairyCharacter f)
    {
        int best = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < _objects.Count; i++)
        {
            float d = f.GlobalPosition.DistanceTo(_objects[i].GlobalPosition);
            if (d <= ReachOf(f, _objects[i]) && d < bestDist) { best = i; bestDist = d; }
        }
        return best;
    }

    // ---------------------------------------------------------------- host rules

    /// <summary>Host: the sender must control the fairy and be close enough to the object.</summary>
    private void HandleGrab(long sender, int fairy, int obj)
    {
        if (!Game.IsServer || fairy < 0 || fairy >= FairyCatalog.Count || !Game.Roster.IsControlledBy(fairy, sender)) return;
        if (obj < -1 || obj >= _objects.Count) return; // -1 is "let go"
        if (obj >= 0)
        {
            var f = Game.Roster.Get(fairy);
            var o = _objects[obj];
            if (f.GlobalPosition.DistanceTo(o.GlobalPosition) > ReachOf(f, o) + 0.5f) return;
        }
        if (_grabbedBy[fairy] != obj) Rpc(nameof(SetGrab), fairy, obj);
    }

    /// <summary>Host: a bot grabs an object (null: lets go), with the same reach rule as a player.</summary>
    public void BotGrab(FairyCharacter bot, HeavyObject obj)
    {
        if (!Game.IsServer || !bot.IsBot) return;
        int fairy = (int)bot.Fairy;
        int index = obj == null ? -1 : _objects.IndexOf(obj);
        if (obj != null && (index < 0 || bot.GlobalPosition.DistanceTo(obj.GlobalPosition) > ReachOf(bot, obj) + 0.5f)) return;
        if (_grabbedBy[fairy] != index) Rpc(nameof(SetGrab), fairy, index);
    }

    /// <summary>Host: a carrier who walks away from a stuck object lets go.</summary>
    public void ReleaseOverstretchedGrabs()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            int obj = _grabbedBy[i];
            if (obj < 0) continue;
            var f = Game.Roster.Get(i);
            var o = _objects[obj];
            if (f.GlobalPosition.DistanceTo(o.GlobalPosition) > ReachOf(f, o) + GrabBreakSlack)
                Rpc(nameof(SetGrab), i, -1);
        }
    }

    // ---------------------------------------------------------------- RPCs

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestGrab(int seat, int fairy, int obj) => HandleGrab(PlayerId.OfSender(this, seat), fairy, obj);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetGrab(int fairy, int obj)
    {
        if (!ApplyGrab(fairy, obj)) return;
        GD.Print(obj >= 0 ? $"{(FairyType)fairy} grabs {_objects[obj].DisplayName}" : $"{(FairyType)fairy} lets go");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncGrabs(int[] grabs)
    {
        for (int i = 0; i < FairyCatalog.Count; i++) ApplyGrab(i, grabs[i]);
    }

    /// <summary>
    /// Returns false when the object is unknown here: the grab arrived before this peer loaded the level
    /// (a host on an older build pushes state too early). Ignoring it keeps the peer playable.
    /// </summary>
    private bool ApplyGrab(int fairy, int obj)
    {
        if (obj >= _objects.Count)
        {
            GD.Print($"Ignored a grab of object {obj}: level objects not loaded yet ({_objects.Count} known)");
            return false;
        }
        var f = Game.Roster.Get(fairy);
        int old = _grabbedBy[fairy];
        if (old >= 0) _objects[old].RemoveCarrier(f);
        _grabbedBy[fairy] = obj;
        f.Carrying = obj >= 0 ? _objects[obj] : null;
        if (obj >= 0) _objects[obj].AddCarrier(f);
        return true;
    }
}
