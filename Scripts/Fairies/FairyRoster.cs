using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Fairies;

/// <summary>
/// The four fairies and who drives each one. All four always exist on every peer.
/// <c>_controllers[i]</c> is the controller id driving fairy i (a peer id online, a local slot id
/// in split-screen) or 0 for a bot. <c>_botFollow[i]</c> is the controller a bot follows, or 0 to wait.
/// The host validates every change (starting fairy, swap, bot order) and broadcasts it.
///
/// RPC naming: Request* (client to host), Set* (host to everyone), Sync* (host to a joining peer).
/// </summary>
public partial class FairyRoster : Node
{
    public Game Game { get; set; }

    private readonly FairyCharacter[] _fairies = new FairyCharacter[FairyCatalog.Count];
    private readonly long[] _controllers = new long[FairyCatalog.Count];
    private readonly long[] _botFollow = new long[FairyCatalog.Count];

    public IReadOnlyList<FairyCharacter> All => _fairies;
    public FairyCharacter this[FairyType type] => _fairies[(int)type];
    public FairyCharacter Get(int index) => _fairies[index];
    public bool IsBot(int index) => _controllers[index] == 0;
    public bool IsControlledBy(int index, long controller) => _controllers[index] == controller;

    /// <summary>The fairy a controller currently drives, or null.</summary>
    public FairyCharacter FairyOfPeer(long controller)
    {
        int index = System.Array.IndexOf(_controllers, controller);
        return index >= 0 ? _fairies[index] : null;
    }

    public override void _Ready()
    {
        var container = new Node3D { Name = "Players" };
        AddChild(container);
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var fairy = new FairyCharacter
            {
                Name = ((FairyType)i).ToString(),
                Fairy = (FairyType)i,
                Position = new Vector3(i * 2f - 3f, -50f, 8f), // parked out of sight until a level places them
                Navigation = Game.Navigation,
            };
            container.AddChild(fairy);
            fairy.AddChild(new FairyJuice { Name = "Juice", Game = Game });
            _fairies[i] = fairy;
        }
    }

    // ---------------------------------------------------------------- placement

    /// <summary>Host: line the fairies up at a level's spawn point.</summary>
    public void PlaceAt(Vector3 spawn)
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
            _fairies[i].GlobalPosition = spawn + new Vector3(i * 1.6f - 2.4f, 0.1f, 0);
    }

    public void SetRespawnPoint(Vector3 point)
    {
        foreach (var fairy in _fairies) fairy.RespawnPoint = point;
    }

    // ---------------------------------------------------------------- session events

    /// <summary>Host: bring a joining peer up to date.</summary>
    public void SendStateTo(long peer)
    {
        RpcId(peer, nameof(SyncControllers), _controllers.ToArray(),
            _fairies.Select(f => f.OwnershipEpoch).ToArray());
        RpcId(peer, nameof(SyncBotOrders), _botFollow.ToArray());
    }

    /// <summary>Host: the leaving player's fairy becomes a bot (and keeps doing what she was doing);
    /// bots that followed them wait in place.</summary>
    public void OnPeerLeft(long peer)
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            if (_controllers[i] == peer) Rpc(nameof(SetController), i, 0L);
            if (_botFollow[i] == peer) Rpc(nameof(SetBotOrder), i, 0L);
        }
    }

    /// <summary>Client: ask the host for a starting fairy once the level is loaded.</summary>
    public void RequestStartingFairy(FairyType wanted) => RpcId(1, nameof(RequestFairy), (int)wanted);

    // ---------------------------------------------------------------- local input

    public void HandleSlotInput(LocalSlot slot)
    {
        if (slot.Rig.Target == null) return;
        var controls = slot.Controls;

        if (controls.Consume(GameAction.Swap) && slot.Rig.Highlighted != null)
            AskToSwap(slot.Id, (int)slot.Rig.Highlighted.Fairy);
        else if (controls.Consume(GameAction.SwapCycle))
            SwapToNextBot(slot);

        if (controls.Consume(GameAction.BotToggle) && slot.Rig.Highlighted != null)
        {
            var bot = slot.Rig.Highlighted;
            AskBotOrder(slot.Id, (int)bot.Fairy, bot.FollowPeer != slot.Id);
        }
        bool followAll = controls.Consume(GameAction.BotsFollowAll);
        bool waitAll = controls.Consume(GameAction.BotsWaitAll);
        if (followAll || waitAll)
        {
            for (int i = 0; i < FairyCatalog.Count; i++)
                if (_controllers[i] == 0) AskBotOrder(slot.Id, i, followAll);
        }
    }

    /// <summary>Fallback swap: the next bot fairy after the slot's current one.</summary>
    public void SwapToNextBot(LocalSlot slot)
    {
        if (slot.Rig.Target == null) return;
        int current = (int)slot.Rig.Target.Fairy;
        for (int step = 1; step < FairyCatalog.Count; step++)
        {
            int next = (current + step) % FairyCatalog.Count;
            if (_controllers[next] == 0) { AskToSwap(slot.Id, next); return; }
        }
    }

    // The host handles its local players' requests directly (sender = the local slot id);
    // a client sends them over the network (the host sees the client's peer id).
    private void AskToSwap(long sender, int target)
    {
        if (Game.IsServer) HandleSwap(sender, target);
        else RpcId(1, nameof(RequestSwap), target);
    }

    private void AskBotOrder(long sender, int fairy, bool follow)
    {
        if (Game.IsServer) HandleBotOrder(sender, fairy, follow);
        else RpcId(1, nameof(RequestBotOrder), fairy, follow);
    }

    // ---------------------------------------------------------------- host rules

    /// <summary>Host: give the requested fairy if she is a bot, otherwise the first bot fairy.</summary>
    public void HandleFairyRequest(long sender, int requested)
    {
        if (!Game.IsServer || _controllers.Contains(sender)) return;
        int wanted = Mathf.Clamp(requested, 0, FairyCatalog.Count - 1);
        if (_controllers[wanted] != 0)
        {
            wanted = System.Array.IndexOf(_controllers, 0L);
            if (wanted < 0) return; // cannot happen while there are at most 4 players
        }
        Rpc(nameof(SetController), wanted, sender);
    }

    /// <summary>Host: move a player into a bot fairy; their old fairy becomes a bot.</summary>
    private void HandleSwap(long sender, int target)
    {
        if (!Game.IsServer || target < 0 || target >= FairyCatalog.Count) return;
        if (_controllers[target] != 0) return; // someone else took her first
        int old = System.Array.IndexOf(_controllers, sender);
        if (old >= 0) Rpc(nameof(SetController), old, 0L);
        Rpc(nameof(SetController), target, sender);
    }

    /// <summary>Host: any player may order any bot to follow them or wait.</summary>
    private void HandleBotOrder(long sender, int fairy, bool follow)
    {
        if (!Game.IsServer || fairy < 0 || fairy >= FairyCatalog.Count) return;
        if (_controllers[fairy] != 0 || !_controllers.Contains(sender)) return;
        long leader = follow ? sender : 0;
        if (_botFollow[fairy] != leader) Rpc(nameof(SetBotOrder), fairy, leader);
    }

    /// <summary>Host: point each following bot at the fairy its leader currently controls.</summary>
    public void AssignFollowTargets()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            FairyCharacter target = null;
            if (_controllers[i] == 0 && _botFollow[i] != 0) target = FairyOfPeer(_botFollow[i]);
            _fairies[i].FollowTarget = target;
        }
    }

    // ---------------------------------------------------------------- RPCs

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestFairy(int requested) => HandleFairyRequest(Multiplayer.GetRemoteSenderId(), requested);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestSwap(int target) => HandleSwap(Multiplayer.GetRemoteSenderId(), target);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestBotOrder(int fairy, bool follow) => HandleBotOrder(Multiplayer.GetRemoteSenderId(), fairy, follow);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetController(int fairy, long controller)
    {
        _controllers[fairy] = controller;
        _fairies[fairy].SetController(controller, _fairies[fairy].OwnershipEpoch + 1);
        // A fairy that changes hands starts with no bot order: a freshly parked bot waits in place
        _botFollow[fairy] = 0;
        GD.Print($"{(FairyType)fairy} -> {(controller == 0 ? "bot" : $"peer {controller}")}");
        UpdateRoles();
        RefreshBotStatus();
        Game.Names.Refresh();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncControllers(long[] controllers, int[] epochs)
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            _controllers[i] = controllers[i];
            _fairies[i].SetController(controllers[i], epochs[i]);
        }
        UpdateRoles();
        RefreshBotStatus();
        Game.Names.Refresh();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetBotOrder(int fairy, long leader)
    {
        _botFollow[fairy] = leader;
        RefreshBotStatus();
        GD.Print($"{(FairyType)fairy} {(leader == 0 ? "waits" : $"follows peer {leader}")}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncBotOrders(long[] orders)
    {
        for (int i = 0; i < FairyCatalog.Count; i++) _botFollow[i] = orders[i];
        RefreshBotStatus();
    }

    // ---------------------------------------------------------------- roles

    /// <summary>Recomputes who simulates each fairy on this instance and points each local camera at its fairy.</summary>
    public void UpdateRoles()
    {
        var slots = Game.Locals.Slots;
        // Online / single player: the one local slot is this peer
        if (!Game.SplitScreen) slots[0].Id = Game.LocalPeer;

        var targets = new Dictionary<LocalSlot, FairyCharacter>();
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var fairy = _fairies[i];
            var slot = slots.FirstOrDefault(s => s.Id != 0 && s.Id == _controllers[i]);
            if (slot != null)
            {
                fairy.Role = ControlRole.LocalPlayer;
                targets[slot] = fairy;
            }
            else
            {
                fairy.Role = Game.IsServer && _controllers[i] == 0 ? ControlRole.Bot : ControlRole.Remote;
            }
            fairy.Rig = slot?.Rig;
            fairy.Controls = slot?.Controls;
        }
        foreach (var slot in slots)
        {
            slot.Rig.LocalPeer = slot.Id;
            slot.Rig.SetTarget(targets.GetValueOrDefault(slot));
        }
    }

    /// <summary>Updates every bot's name tag ("following Swift" / "waiting").</summary>
    public override void _Notification(int what)
    {
        // Name tags are put together from parts, so they do not translate by themselves
        if (what == NotificationTranslationChanged && IsNodeReady()) RefreshBotStatus();
    }

    private void RefreshBotStatus()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var leader = _botFollow[i] != 0 ? FairyOfPeer(_botFollow[i]) : null;
            _fairies[i].SetBotStatus(_botFollow[i], leader != null ? Loc.T("following {0}", leader.Stats.DisplayName) : Loc.T("waiting"));
        }
    }
}
