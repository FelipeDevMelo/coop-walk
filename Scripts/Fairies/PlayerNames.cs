using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Fairies;

/// <summary>
/// What each player is called, shown over their fairy: the Steam name in a Steam session,
/// otherwise "Player N". Keyed by player id (<see cref="PlayerId"/>); a friend sharing a Steam player's
/// screen is "Name (2)".
/// A client sends its own name (<c>RequestName</c>) before asking for a fairy; the host cleans it
/// up, fills in the fallback and broadcasts it.
/// </summary>
public partial class PlayerNames : Node
{
    private const int MaxLength = 24;

    public Game Game { get; set; }

    private readonly Dictionary<long, string> _names = new();

    /// <summary>The name to show in a menu: a made-up one in the player's language.</summary>
    public string Display(long player)
    {
        string name = _names.GetValueOrDefault(player, "");
        return name.StartsWith("Player ") && int.TryParse(name[7..], out int n) ? Loc.T("Player {0}", n) : name;
    }

    /// <summary>Client: tell the host our name. Send before the fairy request.</summary>
    public void Announce() => RpcId(1, nameof(RequestName), OwnSteamName());

    /// <summary>Host: name one of its own players.</summary>
    public void RegisterLocal(long controller) => Assign(controller, Game.Offline ? "" : OwnSteamName());

    /// <summary>Host: name a friend who sits at another player's machine (or this one).</summary>
    public void RegisterGuest(long player)
    {
        if (_names.ContainsKey(player)) return;
        string suffix = $" ({PlayerId.SeatOf(player) + 1})";
        string owner = Multiplayer.MultiplayerPeer is SteamPeer ? _names.GetValueOrDefault(PlayerId.PeerOf(player), "") : "";
        if (owner.Length > MaxLength - suffix.Length) owner = owner[..(MaxLength - suffix.Length)];
        Assign(player, owner == "" ? "" : owner + suffix);
    }

    /// <summary>Host: bring a joining peer up to date.</summary>
    public void SendStateTo(long peer)
    {
        foreach (var (controller, name) in _names) RpcId(peer, nameof(SetName), controller, name);
    }

    /// <summary>Host: forget a player who left.</summary>
    public void Forget(long player)
    {
        if (_names.ContainsKey(player)) Rpc(nameof(SetName), player, "");
    }

    /// <summary>Puts each player's name over the fairy they control. Call when fairies change hands.</summary>
    public void Refresh()
    {
        foreach (var fairy in Game.Roster.All)
        {
            string name = _names.GetValueOrDefault(fairy.Controller, "");
            if (fairy.PlayerName == name) continue;
            fairy.PlayerName = name;
            if (name != "") GD.Print($"Tag: {fairy.Fairy} shows {name}");
        }
    }

    private string OwnSteamName() =>
        Multiplayer.MultiplayerPeer is SteamPeer ? SteamService.MyName : "";

    private void Assign(long controller, string wanted)
    {
        string name = (wanted ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
        if (name.Length > MaxLength) name = name[..MaxLength];
        if (name == "")
        {
            int n = 1;
            while (_names.Values.Contains($"Player {n}")) n++;
            name = $"Player {n}";
        }
        Rpc(nameof(SetName), controller, name);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestName(string wanted)
    {
        long sender = Multiplayer.GetRemoteSenderId();
        if (Game.IsServer && !_names.ContainsKey(sender)) Assign(sender, wanted);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetName(long controller, string name)
    {
        if (name == "") _names.Remove(controller);
        else _names[controller] = name;
        Refresh();
    }
}
