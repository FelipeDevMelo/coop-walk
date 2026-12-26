using Godot;
using Steamworks;
using System.Linq;

namespace CoopWalk.Networking;

/// <summary>
/// Starts and ends play sessions, whatever the transport:
/// LAN / direct IP (ENet), Steam lobbies (<see cref="SteamPeer"/>) or offline on one machine.
/// Every kind can have several players at a machine; the friends are seated by <see cref="CouchPlayers"/>.
/// Also reacts to the multiplayer signals (peers joining and leaving, connection lost) and
/// hands joining peers to the systems that must bring them up to date.
/// How a client's side of it ends (failed join, lost connection) is <see cref="ClientConnection"/>'s job.
/// </summary>
public partial class SessionManager : Node
{
    /// <summary>The LAN port. Only tests change it, to run several sessions on one machine.</summary>
    public static int Port { get; set; } = 7777;
    // Longest wait from asking to join until the level is loaded. Steam's is above SteamPeer's own timeout.
    private const double LanJoinSeconds = 12;
    private const double SteamJoinSeconds = 30;

    public Game Game { get; set; }

    private SteamPeer _steamPeer;
    private ClientConnection _client;
    private static bool _inviteUsed; // the launch invite counts once, not again after each scene reload

    public override void _Ready()
    {
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        _client = new ClientConnection { Name = "Client", Game = Game };
        AddChild(_client);

        // Steam is optional: without the Steam client, LAN/IP and split-screen still work
        if (SteamService.Init())
        {
            SteamService.LobbyCreated += OnSteamLobbyCreated;
            SteamService.LobbyJoined += OnSteamLobbyJoined;
            SteamService.JoinRequested += OnSteamJoinRequested;
            SteamService.MemberLeft += OnSteamMemberLeft;
            SteamService.Failed += OnSteamFailed;
        }
        Game.Menu.SetSteamStatus(SteamService.IsReady ? Loc.T("Steam: signed in as {0}", SteamService.MyName) : SteamService.InitError);

        // Launched from a Steam invite ("+connect_lobby <id>")
        var inviteLobby = SteamService.LobbyFromCommandLine();
        if (!_inviteUsed && SteamService.IsReady && inviteLobby != CSteamID.Nil) JoinSteam(inviteLobby, "Joining Steam lobby...");
        _inviteUsed = true;
    }

    public override void _ExitTree()
    {
        SteamService.LobbyCreated -= OnSteamLobbyCreated;
        SteamService.LobbyJoined -= OnSteamLobbyJoined;
        SteamService.JoinRequested -= OnSteamJoinRequested;
        SteamService.MemberLeft -= OnSteamMemberLeft;
        SteamService.Failed -= OnSteamFailed;
    }

    public override void _Process(double delta)
    {
        SteamService.RunCallbacks();
        if (Input.IsActionJustPressed(InputSetup.InviteFriends)) InviteFriends();
    }

    /// <summary>F2: open the Steam invite dialog, or invite the friends in the game when there is no overlay.</summary>
    public void InviteFriends()
    {
        var message = SteamService.InviteFriends();
        GD.Print(message == "" ? "Invite friends: opened the Steam overlay dialog" : $"Invite friends: {message}");
        if (message != "") Game.Menu.ShowBanner(message);
    }

    // ---------------------------------------------------------------- LAN / IP

    public void HostLan()
    {
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateServer(Port, Game.MaxPlayers);
        if (err != Error.Ok) { Game.Menu.SetStatus(Loc.T("Failed to host: {0}", err)); return; }
        StartHosting(peer);
        Game.Menu.SetStatus(Loc.T("Hosting {0} on port {1}", Game.Levels.Current.DisplayName, Port));
    }

    public void JoinLan(string address)
    {
        // Checked first: ENet logs an engine error for a name it cannot resolve
        if (address == "" || (!address.IsValidIPAddress() && IP.ResolveHostname(address) == ""))
        {
            _client.ShowMessage(Loc.T("Could not join: \"{0}\" is not a known address.", address));
            return;
        }
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateClient(address, Port);
        if (err != Error.Ok) { _client.ShowMessage(Loc.T("Could not join {0}: {1}", address, err)); return; }
        _client.Begin(new JoinTarget(false, address), LanJoinSeconds);
        StartJoining(peer, Loc.T("Connecting to {0}...", address));
    }

    // ---------------------------------------------------------------- Steam

    /// <summary>Host over Steam: create a friends-only lobby; the game starts once it exists.</summary>
    public void HostSteam()
    {
        if (!SteamService.IsReady) { Game.Menu.SetStatus(SteamService.InitError); return; }
        Game.Menu.SetStatus("Creating Steam lobby...");
        SteamService.CreateLobby(Game.Menu.ChosenLevelId);
    }

    /// <summary>Join a Steam lobby by its ID (fallback when the overlay invite is not available).</summary>
    public void JoinSteamLobby(string text)
    {
        if (!SteamService.IsReady) { Game.Menu.SetStatus(SteamService.InitError); return; }
        if (!ulong.TryParse(text.Trim(), out var id)) { Game.Menu.SetStatus("Paste the host's Steam lobby ID in the field first."); return; }
        JoinSteam(new CSteamID(id), "Joining Steam lobby...");
    }

    private void JoinSteam(CSteamID lobby, string status)
    {
        Game.Menu.SetStatus(status);
        _client.Begin(new JoinTarget(true, lobby.m_SteamID.ToString()), SteamJoinSeconds);
        SteamService.JoinLobby(lobby);
    }

    private void OnSteamLobbyCreated(CSteamID lobby)
    {
        _steamPeer = new SteamPeer();
        _steamPeer.CreateServer();
        StartHosting(_steamPeer);
        DisplayServer.ClipboardSet(lobby.m_SteamID.ToString());
        Game.Menu.SetStatus(Loc.T("Hosting {0} on Steam. F2 / Back: invite friends. Lobby ID {1} (copied to clipboard)",
                            Game.Levels.Current.DisplayName, lobby.m_SteamID));
        Game.Menu.ShowBanner("Steam lobby ready: press F2 to invite friends");
    }

    /// <summary>A friend's invite was accepted while the game is running.</summary>
    private void OnSteamJoinRequested(CSteamID lobby)
    {
        if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer or SteamPeer) return; // already in a game
        JoinSteam(lobby, "Joining your friend's Steam lobby...");
    }

    private void OnSteamLobbyJoined(CSteamID lobby, CSteamID host)
    {
        _steamPeer = new SteamPeer();
        _steamPeer.CreateClient(host);
        _client.Begin(new JoinTarget(true, lobby.m_SteamID.ToString()), SteamJoinSeconds);
        StartJoining(_steamPeer, Loc.T("Connecting to {0} over Steam...", SteamService.FriendName(host)));
    }

    private void OnSteamMemberLeft(CSteamID user) => _steamPeer?.OnSteamUserLeft(user);

    private void OnSteamFailed(string message)
    {
        _client.Stop();
        _client.ShowMessage(message);
        Game.Menu.Open();
    }

    /// <summary>Client: back into the game we lost the connection to.</summary>
    public void Rejoin()
    {
        var target = LostSession.Target;
        if (target == null) return;
        if (target.IsSteam) JoinSteamLobby(target.Address);
        else JoinLan(target.Address);
    }

    // ---------------------------------------------------------------- local split-screen

    /// <summary>
    /// Offline local co-op for 2 to 4 players on one machine. The game is its own host with no network.
    /// </summary>
    public void StartSplitScreen(int players)
    {
        _client.Forget();
        players = Mathf.Clamp(players, 1, Game.MaxPlayers);
        Game.Offline = true;
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        Game.LocalPeer = 1;
        Game.IsServer = true;
        Game.Levels.Load(Game.Menu.ChosenLevelId);

        Game.Menu.Close();
        SeatEveryone(players);
        Game.CaptureMouse();
        GD.Print($"Split-screen started: {string.Join(", ", Game.Locals.Slots.Select(s => $"P{s.Seat + 1} {s.Controls.DeviceName}"))}");
        Game.Menu.SetStatus(Loc.T("Local split-screen: {0} players on {1}", players, Game.Levels.Current.DisplayName));
    }

    // ---------------------------------------------------------------- common

    /// <summary>Common hosting setup, whatever the transport.</summary>
    private void StartHosting(MultiplayerPeer peer)
    {
        _client.Forget();
        Multiplayer.MultiplayerPeer = peer;
        Game.LocalPeer = 1;
        Game.IsServer = true;
        Game.Levels.Load(Game.Menu.ChosenLevelId);
        Game.Menu.Close();
        SeatEveryone(Game.Menu.OnlinePlayers);
        Game.CaptureMouse();
    }

    /// <summary>Host: the players at this machine choose their fairies in the lobby, or without it take them in order.</summary>
    private void SeatEveryone(int players)
    {
        Game.Roster.UpdateRoles();
        Game.Names.RegisterLocal(1);
        if (!Game.Lobby.Skip)
        {
            Game.Lobby.Gather();
            Game.LobbyPlayers.Open(players);
            return;
        }
        Game.Roster.AskForFairy(0, (int)Game.Menu.ChosenFairy);
        Game.Couch.Seat(players);
    }

    private void StartJoining(MultiplayerPeer peer, string status)
    {
        Multiplayer.MultiplayerPeer = peer;
        if (Game.Lobby.Skip) Game.Couch.Plan(Game.Menu.OnlinePlayers);
        Game.Menu.Close();
        Game.CaptureMouse();
        Game.Menu.SetStatus(status);
    }

    private void OnPeerConnected(long id)
    {
        // Logged on every instance: a client that misses another client here cannot send it voice or movement
        GD.Print($"Peer {id} visible; peers now: {string.Join(", ", Multiplayer.GetPeers())}");
        // Nothing is sent here: the joining client asks for the level and state once it is
        // connected (LevelManager.AskForLevel).
    }

    private void OnPeerDisconnected(long id)
    {
        if (!Game.IsServer) return;
        Game.Levels.OnPeerLeft(id);
        Game.Lobby.OnPeerLeft(id);
        Game.Roster.OnPeerLeft(id);
    }

    private void OnConnectedToServer()
    {
        Game.LocalPeer = Multiplayer.GetUniqueId();
        Game.IsServer = false;
        Game.Menu.SetStatus("Connected! Loading level...");
        Game.Roster.UpdateRoles();
        // The host answers with the level to load; we get a fairy once it is loaded
        Game.Levels.AskForLevel();
    }

    /// <summary>Client: four players are in already, counting the ones who share a screen.</summary>
    public void OnGameFull()
    {
        string message = Loc.T("The game is full: every fairy has a player.");
        if (Game.Levels.Current == null) _client.LeaveWithMessage(message);
        else _client.LeaveLoadedWithMessage(message); // the last place went while we were loading
    }

    /// <summary>
    /// Client: the host runs another release build. If a newer build exists than ours we are the outdated
    /// one, so update right away (the player only has to join again); if we already have the newest, the
    /// host is the outdated one and must update.
    /// </summary>
    public void OnBuildMismatch(string hostBuild)
    {
        var updater = Game.Updater;
        string behind = Loc.T("The host is on build {0} and you are on {1}. ", hostBuild, BuildInfo.Short);
        if (updater.State == Updater.UpdateState.Available)
        {
            _client.LeaveWithMessage(behind + Loc.T("Updating now, the game will restart: join again after that."));
            updater.Install();
        }
        else if (updater.State == Updater.UpdateState.UpToDate)
            _client.LeaveWithMessage(behind + Loc.T("You have the newest build: ask the host to update."));
        else
            _client.LeaveWithMessage(behind + Loc.T("Update to the latest build (menu button or download) and join again."));
    }

    /// <summary>
    /// The player chose to leave (pause menu). Same clean reset as losing the host: reload the whole
    /// scene. A leaving host ends the session, so its clients get ServerDisconnected and reset too.
    /// </summary>
    public void LeaveSession()
    {
        GD.Print("Left the session from the pause menu");
        _client.Forget();
        Disconnect();
        _client.ReloadToMenu();
    }

    public void QuitGame()
    {
        Disconnect();
        GetTree().Quit();
    }

    /// <summary>
    /// Close before dropping the peer: otherwise the other side is not told we left and the port
    /// stays taken, so hosting or joining again fails.
    /// </summary>
    public void Disconnect()
    {
        Multiplayer.MultiplayerPeer?.Close();
        Multiplayer.MultiplayerPeer = null;
        SteamService.LeaveLobby();
    }
}
