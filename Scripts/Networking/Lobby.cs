using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CoopWalk.Networking;

/// <summary>A player in the lobby: the fairy they look at and whether they chose her.</summary>
public readonly record struct LobbySeat(long Player, FairyType Fairy, bool Ready);

/// <summary>
/// Choosing fairies before playing. The level is already loaded underneath, but a player gets a fairy only
/// once they chose one here. The host keeps the seats, so two players can never have the same fairy, and
/// sends every change to everyone. While the group gathers, a countdown runs once all are ready; whoever
/// joins later chooses among the fairies that are left and goes straight in, with the friends at their machine.
/// What each machine shows and presses is <see cref="LobbyPlayers"/>.
///
/// RPC naming as in <see cref="FairyRoster"/>.
/// </summary>
public partial class Lobby : Node
{
    public const int CountdownSeconds = 3;

    public Game Game { get; set; }

    /// <summary>Everyone gets a fairy at once, with no lobby: sessions started from the command line for tests.</summary>
    public bool Skip { get; set; }

    /// <summary>Everybody choosing right now, in the order they came.</summary>
    public IReadOnlyList<LobbySeat> Seats => _seats;

    /// <summary>The game has not started: the group is still choosing.</summary>
    public bool Gathering { get; private set; }

    /// <summary>Seconds left until the game starts, or 0 when no countdown runs.</summary>
    public int Countdown { get; private set; }

    /// <summary>How many more players fit in the session.</summary>
    public int Room => Game.Roster.BotCount - _seats.Count;

    public bool EveryoneReady => _seats.Count > 0 && _seats.All(s => s.Ready);

    private List<LobbySeat> _seats = new();
    private double _left;
    private bool _startAnyway; // the host does not wait for more friends

    public LobbySeat? Find(long player)
    {
        int i = IndexOf(player);
        return i < 0 ? null : _seats[i];
    }

    /// <summary>Someone here chose this fairy, but does not have her yet.</summary>
    public bool Reserved(FairyType fairy) => _seats.Any(s => s.Ready && s.Fairy == fairy);

    /// <summary>Chosen here or already played.</summary>
    public bool Taken(FairyType fairy) => Reserved(fairy) || !Game.Roster.IsBot((int)fairy);

    // ---------------------------------------------------------------- what a machine asks for

    /// <summary>Host: a new game, whose group starts by choosing.</summary>
    public void Gather() => Gathering = true;

    public void AskSeat(int seat)
    {
        if (Game.IsServer) Sit(PlayerId.Of(Game.LocalPeer, seat));
        else RpcId(1, nameof(RequestSeat), seat);
    }

    public void AskLook(int seat, FairyType fairy)
    {
        if (Game.IsServer) Look(PlayerId.Of(Game.LocalPeer, seat), (int)fairy);
        else RpcId(1, nameof(RequestLook), seat, (int)fairy);
    }

    /// <summary>Takes the fairy this player looks at, or gives her back.</summary>
    public void AskChoose(int seat, bool ready)
    {
        if (Game.IsServer) Choose(PlayerId.Of(Game.LocalPeer, seat), ready);
        else RpcId(1, nameof(RequestChoose), seat, ready);
    }

    /// <summary>A friend sharing this screen does not play after all.</summary>
    public void AskLeave(int seat)
    {
        if (Game.IsServer) Leave(PlayerId.Of(Game.LocalPeer, seat));
        else RpcId(1, nameof(RequestLeave), seat);
    }

    /// <summary>Host: start with who is here, once they are all ready. The others can still join later.</summary>
    public void StartAnyway()
    {
        if (Game.IsServer && Gathering && EveryoneReady) _startAnyway = true;
    }

    // ---------------------------------------------------------------- host rules

    public void OnPeerLeft(long peer)
    {
        if (_seats.RemoveAll(s => PlayerId.PeerOf(s.Player) == peer) > 0) Changed();
    }

    /// <summary>Host: bring a joining peer up to date.</summary>
    public void SendStateTo(long peer) => RpcId(peer, nameof(SetSeats), Players(), Fairies(), Readies(), Gathering, Countdown);

    private void Sit(long player)
    {
        if (player <= 0 || IndexOf(player) >= 0 || Game.Roster.FairyOf(player) != null) return;
        if (Room <= 0)
        {
            Game.Roster.Refuse(player);
            return;
        }
        if (PlayerId.SeatOf(player) > 0) Game.Names.RegisterGuest(player);
        // Starts in front of a fairy nobody has or looks at
        var order = Enumerable.Range(0, FairyCatalog.Count).Select(i => (FairyType)i);
        var fairy = order.OrderBy(f => Taken(f) ? 2 : _seats.Any(s => s.Fairy == f) ? 1 : 0).First();
        _seats.Add(new LobbySeat(player, fairy, false));
        GD.Print($"Lobby: player {PlayerId.Describe(player)} is choosing");
        Changed();
    }

    private void Look(long player, int fairy)
    {
        int i = IndexOf(player);
        if (i < 0 || _seats[i].Ready || fairy < 0 || fairy >= FairyCatalog.Count) return;
        _seats[i] = _seats[i] with { Fairy = (FairyType)fairy };
        Changed();
    }

    private void Choose(long player, bool ready)
    {
        int i = IndexOf(player);
        if (i < 0 || _seats[i].Ready == ready || (ready && Taken(_seats[i].Fairy))) return; // the first to confirm has her
        _seats[i] = _seats[i] with { Ready = ready };
        GD.Print($"Lobby: player {PlayerId.Describe(player)} {(ready ? "chose" : "gave back")} {_seats[i].Fairy}");
        if (!Gathering) GiveTo(PlayerId.PeerOf(player));
        Changed();
    }

    private void Leave(long player)
    {
        int i = IndexOf(player);
        if (i < 0 || PlayerId.SeatOf(player) == 0) return; // the first player leaves by leaving the game
        _seats.RemoveAt(i);
        Game.Names.Forget(player);
        if (!Gathering) GiveTo(PlayerId.PeerOf(player)); // the others there may only have waited for this one
        Changed();
    }

    public override void _Process(double delta)
    {
        if (!Gathering || !Game.IsActiveHost) return;
        if (!CanStart())
        {
            if (Countdown == 0) return;
            Countdown = 0;
            Send();
            return;
        }
        if (Countdown == 0) _left = CountdownSeconds;
        else _left -= delta;
        if (_left <= 0)
        {
            Start();
            return;
        }
        int now = Mathf.CeilToInt(_left);
        if (now == Countdown) return;
        Countdown = now;
        Send();
    }

    /// <summary>
    /// Everyone is ready. An online host alone would leave before any friend arrives, so then, or while a
    /// machine is still coming in, it takes the host's word.
    /// </summary>
    private bool CanStart()
    {
        if (!EveryoneReady) return false;
        if (Game.Offline || _startAnyway) return true;
        var peers = Multiplayer.GetPeers();
        return peers.Length > 0 && peers.All(p => _seats.Any(s => PlayerId.PeerOf(s.Player) == p));
    }

    private void Start()
    {
        Gathering = false;
        Countdown = 0;
        GD.Print("Lobby: the game starts");
        foreach (var peer in _seats.Select(s => PlayerId.PeerOf(s.Player)).Distinct().ToList()) GiveTo(peer);
        Send();
    }

    /// <summary>Hands their fairies to the players of a machine, once all of them have chosen.</summary>
    private void GiveTo(long peer)
    {
        var seats = _seats.Where(s => PlayerId.PeerOf(s.Player) == peer).ToList();
        if (seats.Any(s => !s.Ready)) return;
        foreach (var seat in seats)
        {
            _seats.Remove(seat); // first: from here on she is not reserved but asked for
            Game.Roster.HandleFairyRequest(seat.Player, (int)seat.Fairy);
        }
    }

    private void Changed()
    {
        if (!EveryoneReady) _startAnyway = false;
        Send();
    }

    private void Send() => Rpc(nameof(SetSeats), Players(), Fairies(), Readies(), Gathering, Countdown);

    private int IndexOf(long player) => _seats.FindIndex(s => s.Player == player);
    private long[] Players() => _seats.Select(s => s.Player).ToArray();
    private int[] Fairies() => _seats.Select(s => (int)s.Fairy).ToArray();
    private int[] Readies() => _seats.Select(s => s.Ready ? 1 : 0).ToArray();

    // ---------------------------------------------------------------- RPCs

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestSeat(int seat)
    {
        if (Game.IsServer) Sit(PlayerId.OfSender(this, seat));
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestLook(int seat, int fairy)
    {
        if (Game.IsServer) Look(PlayerId.OfSender(this, seat), fairy);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestChoose(int seat, bool ready)
    {
        if (Game.IsServer) Choose(PlayerId.OfSender(this, seat), ready);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestLeave(int seat)
    {
        if (Game.IsServer) Leave(PlayerId.OfSender(this, seat));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetSeats(long[] players, int[] fairies, int[] ready, bool gathering, int countdown)
    {
        if (!Game.IsServer)
        {
            _seats = players.Select((p, i) => new LobbySeat(p, (FairyType)fairies[i], ready[i] != 0)).ToList();
            (Gathering, Countdown) = (gathering, countdown);
        }
        Game.LobbyPlayers.OnSeatsChanged();
    }
}
