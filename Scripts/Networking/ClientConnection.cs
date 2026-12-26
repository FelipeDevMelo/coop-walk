using Godot;

namespace CoopWalk.Networking;

/// <summary>
/// The client side of a connection, whatever the transport. A client's session always ends in the main
/// menu with a message: a join that fails or takes too long, a host that refuses us, or a connection
/// lost in game, which can then be rejoined (<see cref="LostSession"/>).
/// </summary>
public partial class ClientConnection : Node
{
    public Game Game { get; set; }

    private JoinTarget _target;   // the game we are joining or playing in
    private ulong _joinDeadline;  // when the join in progress gives up (ms), 0 when none is

    public override void _Ready()
    {
        Multiplayer.ConnectionFailed += OnConnectionFailed;
        Multiplayer.ServerDisconnected += OnServerDisconnected;
        // Back from a lost connection: say what happened
        if (LostSession.Notice != null)
        {
            ShowMessage(LostSession.Notice);
            LostSession.Notice = null;
        }
    }

    /// <summary>A join starts, or enters its next step: it has this long to get the level loaded.</summary>
    public void Begin(JoinTarget target, double seconds)
    {
        _target = target;
        _joinDeadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
    }

    /// <summary>The join in progress is over, and someone else says why.</summary>
    public void Stop() => _joinDeadline = 0;

    /// <summary>The player moved on to something else: no join pending and nothing to rejoin.</summary>
    public void Forget()
    {
        Stop();
        LostSession.Target = null;
    }

    public override void _Process(double delta)
    {
        if (_joinDeadline == 0) return;
        if (!Game.IsServer && Game.Levels.Current != null) Forget(); // joined
        else if (Time.GetTicksMsec() > _joinDeadline) FailJoin(Loc.T("the host did not answer in time."));
    }

    /// <summary>Drop the connection, go back to the menu and say why.</summary>
    public void LeaveWithMessage(string message)
    {
        GD.Print($"Left the session: {message}");
        Stop();
        Game.Session.Disconnect();
        if (Game.Pause.IsOpen) Game.Pause.Resume(); // opened while connecting: it would cover the menu
        ShowMessage(message);
        Game.Menu.Open();
    }

    /// <summary>The same once the level is loaded: that takes a clean reset.</summary>
    public void LeaveLoadedWithMessage(string message)
    {
        LostSession.Notice = message;
        Forget();
        Game.Session.Disconnect();
        ReloadToMenu();
    }

    public void ShowMessage(string message)
    {
        GD.Print($"Menu message: {message}");
        Game.Menu.SetStatus(message);
        Game.Menu.ShowBanner(message);
    }

    /// <summary>Simplest clean reset after a session: reload the whole scene.</summary>
    public void ReloadToMenu()
    {
        // Nothing of the old session may run another frame: without a peer it only logs errors
        Game.ProcessMode = ProcessModeEnum.Disabled;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
    }

    private void FailJoin(string reason) => LeaveWithMessage(Loc.T("Could not join {0}: {1}", _target.ToString(), reason));

    private void OnConnectionFailed() => FailJoin(Loc.T("no answer from the host."));

    /// <summary>The host left or the connection dropped (neither transport says which).</summary>
    private void OnServerDisconnected()
    {
        if (_joinDeadline != 0)
        {
            FailJoin(Loc.T("the host closed the connection."));
            return;
        }
        LostSession.Target = _target;
        LostSession.Players = Mathf.Max(Game.Locals.Slots.Count, Game.LobbyPlayers.Count);
        LostSession.Notice = Loc.T("Disconnected: the host left the game or the connection was lost.");
        GD.Print($"Lost the connection to {_target}");
        // The dead peer is not closed: there is nobody left to tell
        Multiplayer.MultiplayerPeer = null;
        SteamService.LeaveLobby();
        ReloadToMenu();
    }
}
