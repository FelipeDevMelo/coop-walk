using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Fairies;

/// <summary>
/// What each player is called, shown over their fairy: the Steam name in a Steam session,
/// otherwise "Player N". Keyed by controller id (peer id online, slot id in split-screen).
/// A client sends its own name (<c>RequestName</c>) before asking for a fairy; the host cleans it
/// up, fills in the fallback and broadcasts it.
/// </summary>
public partial class PlayerNames : Node
{
    private const int MaxLength = 24;

    public Game Game { get; set; }

    private readonly Dictionary<long, string> _names = new();

    /// <summary>Client: tell the host our name. Send before the fairy request.</summary>
    public void Announce() => RpcId(1, nameof(RequestName), OwnSteamName());

    /// <summary>Host: name one of its own players.</summary>
    public void RegisterLocal(long controller) => Assign(controller, Game.SplitScreen ? "" : OwnSteamName());

    /// <summary>Host: bring a joining peer up to date.</summary>
    public void SendStateTo(long peer)
    {
        foreach (var (controller, name) in _names) RpcId(peer, nameof(SetName), controller, name);
    }

    /// <summary>Host: forget a player who left.</summary>
    public void OnPeerLeft(long peer)
    {
        if (_names.ContainsKey(peer)) Rpc(nameof(SetName), peer, "");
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
