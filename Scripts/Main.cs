using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk;

/// <summary>
/// Main scene: network menu, prototype world, fairy control, flower magic and puzzle logic.
/// All four fairies always exist. Each one is controlled by a player or by a bot (simulated by the host).
/// Players can swap into a bot fairy at any time; the host validates every control change.
/// The host runs all world effects (carried objects, swarm, growing plants, revealed platforms)
/// and replicates them; clients only send their own fairy's input state.
/// </summary>
public partial class Main : Node3D
{
    private const int Port = 7777;
    private const int MaxPlayers = 4;
    private const float GrabReach = 1.0f;      // extra distance beyond touching
    private const float GrabBreakSlack = 2.5f; // carriers this far from the object let go
    private const float SwarmRange = 15f;
    private const float PlantAimRadius = 2.5f;
    private const float PlantCastRange = 15f;
    private const float LanternRevealRadius = 10f;

    // Current level and its elements (collected by type when the level loads)
    private Level _level;
    private string _levelId;
    private readonly List<Door> _doors = new();
    private readonly List<Checkpoint> _checkpoints = new();
    private readonly List<Sprout> _sprouts = new();
    private int _respawnOrder;
    private readonly HashSet<long> _readyPeers = new(); // host: peers that finished loading the level

    // Fairy control: _controllers[i] is the peer id driving fairy i, or 0 for a bot
    private readonly FairyCharacter[] _fairies = new FairyCharacter[FairyCatalog.Count];
    private readonly long[] _controllers = new long[FairyCatalog.Count];
    private long _localPeer; // 0 while offline
    private bool _isServer;

    // Bot orders: _botFollow[i] is the peer id bot fairy i follows, or 0 to wait in place
    private readonly long[] _botFollow = new long[FairyCatalog.Count];

    // Magic world objects
    private readonly List<HeavyObject> _objects = new();
    private readonly int[] _grabbedBy = Enumerable.Repeat(-1, FairyCatalog.Count).ToArray(); // object index per fairy
    private readonly List<GrowPlant> _plants = new();
    private readonly List<HiddenPlatform> _hidden = new();
    private Swarm _swarm;
    private VoiceChat _voice;
    private SteamPeer _steamPeer;
    private Label _steamLabel;

    // Local players on this machine: one in online / single player, up to four in split-screen
    private readonly List<LocalSlot> _slots = new();
    private bool _splitScreen;
    private OptionButton _splitPicker;

    private Node3D _players;
    private CameraRig _rig;
    private Control _menu;
    private Label _status;
    private LineEdit _ip;
    private OptionButton _fairyPicker;
    private OptionButton _levelPicker;
    private Label _banner;

    private FairyType ChosenFairy => (FairyType)_fairyPicker.Selected;
    private FairyCharacter Fairy(FairyType type) => _fairies[(int)type];

    public override void _Ready()
    {
        InputSetup.Register();
        Net.IsPeerReady = peer => peer == 1 || _readyPeers.Contains(peer);
        _players = new Node3D { Name = "Players" };
        AddChild(_players);
        SpawnFairies();
        _swarm = new Swarm { Name = "Swarm", Position = new Vector3(0, -50, 0) };
        AddChild(_swarm);
        _voice = new VoiceChat
        {
            Name = "Voice",
            FairyOfPeer = peer =>
            {
                int index = System.Array.IndexOf(_controllers, peer);
                return index >= 0 ? _fairies[index] : null;
            },
            // No voice in local split-screen: everyone is in the same room
            CanTalk = () => !_splitScreen && _rig.Target != null &&
                            Multiplayer.MultiplayerPeer?.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected,
        };
        AddChild(_voice);
        var controls = new ActionInput();
        _rig = new CameraRig { Name = "CameraRig", Controls = controls };
        AddChild(_rig);
        _slots.Add(new LocalSlot { Id = 0, Controls = controls, Rig = _rig });
        BuildMenu();

        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectedToServer += () =>
        {
            _localPeer = Multiplayer.GetUniqueId();
            _isServer = false;
            _status.Text = "Connected! Loading level...";
            UpdateRoles();
            // The host answers with ClientLoadLevel; we pick a fairy once the level is loaded
        };
        Multiplayer.ConnectionFailed += () =>
        {
            _status.Text = "Connection failed.";
            _menu.Visible = true;
            Input.MouseMode = Input.MouseModeEnum.Visible;
            Multiplayer.MultiplayerPeer = null;
        };
        // Simplest clean reset: drop the connection and reload the scene
        Multiplayer.ServerDisconnected += () =>
        {
            Multiplayer.MultiplayerPeer = null;
            SteamService.LeaveLobby();
            Input.MouseMode = Input.MouseModeEnum.Visible;
            GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
        };

        // Steam is optional: without the Steam client, LAN/IP play still works
        if (SteamService.Init())
        {
            SteamService.LobbyCreated += OnSteamLobbyCreated;
            SteamService.LobbyJoined += OnSteamLobbyJoined;
            SteamService.JoinRequested += OnSteamJoinRequested;
            SteamService.MemberLeft += OnSteamMemberLeft;
            SteamService.Failed += OnSteamFailed;
        }
        _steamLabel.Text = SteamService.IsReady
            ? $"Steam: signed in as {SteamService.MyName}"
            : SteamService.InitError;

        ParseTestArgs();

        // Launched from a Steam invite ("+connect_lobby <id>")
        var inviteLobby = SteamService.LobbyFromCommandLine();
        if (SteamService.IsReady && inviteLobby != Steamworks.CSteamID.Nil) SteamService.JoinLobby(inviteLobby);
    }

    // ---------------------------------------------------------------- testing shortcuts

    // --level=<id>     pick the level to host (caatinga, test)
    // --fairy=<name>   pick the starting fairy
    // --host / --join=<ip>
    // --auto-swap[=s]  swap to the next free fairy s seconds (default 1) after getting one
    // --press=<a,b>    hold input actions (e.g. magic, grab, move_forward) from one second after getting a fairy
    // --log-positions  host prints every fairy's position every two seconds
    private bool _autoSwap;
    private double _autoSwapDelay = 1.0;
    private string _autoPress;
    private double _autoTimer;
    private bool _logPositions;
    private double _logTimer;

    // --photo=<file.png>  (windowed, with --host) photograph the four fairies from the front, save, quit
    private string _photoPath;
    private double _photoTimer;
    private Camera3D _photoCamera;

    private void TickPhoto(double delta)
    {
        if (_photoPath == null || _level == null) return;
        _photoTimer += delta;
        // In split-screen the photo is just the whole screen (all views)
        if (_photoCamera == null && _photoTimer > 1.5 && !_splitScreen)
        {
            var spawn = _level.SpawnPoint;
            _photoCamera = new Camera3D { Current = true, Fov = 40 };
            AddChild(_photoCamera);
            _photoCamera.GlobalPosition = spawn + new Vector3(0, 1.6f, -6.5f);
            _photoCamera.LookAt(spawn + new Vector3(0, 1.0f, 0), Vector3.Up);
            foreach (var fairy in _fairies) fairy.Rotation = Vector3.Zero; // face the camera (-Z)
        }
        if (_photoTimer > 2.5)
        {
            var err = GetViewport().GetTexture().GetImage().SavePng(_photoPath);
            GD.Print(err == Error.Ok ? $"Photo saved to {_photoPath}" : $"Photo failed: {err}");
            _photoPath = null;
            GetTree().Quit();
        }
    }

    private void ParseTestArgs()
    {
        var args = OS.GetCmdlineUserArgs();
        foreach (var arg in args)
        {
            if (arg.StartsWith("--fairy=") &&
                System.Enum.TryParse<FairyType>(arg.Substring(8), true, out var fairy))
                _fairyPicker.Select((int)fairy);
            else if (arg == "--auto-swap") _autoSwap = true;
            else if (arg.StartsWith("--auto-swap=") && double.TryParse(arg.Substring(12),
                         System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var delay))
            {
                _autoSwap = true;
                _autoSwapDelay = delay;
            }
            else if (arg.StartsWith("--press=")) _autoPress = arg.Substring(8);
            else if (arg == "--log-positions") _logPositions = true;
            else if (arg.StartsWith("--photo=")) _photoPath = arg.Substring(8);
            else if (arg == "--voice-tone") _voice.TestTone = true;
            else if (arg.StartsWith("--level="))
            {
                int index = System.Array.FindIndex(Levels, l => l.Id == arg.Substring(8));
                if (index >= 0) _levelPicker.Select(index);
            }
        }
        foreach (var arg in args)
        {
            if (arg == "--host") Host();
            else if (arg.StartsWith("--join=")) Join(arg.Substring(7));
            else if (arg.StartsWith("--split=") && int.TryParse(arg.Substring(8), out int players)) StartSplitScreen(players);
        }
    }

    private void TickTestShortcuts(double delta)
    {
        if (_rig.Target == null || (!_autoSwap && _autoPress == null)) return;
        _autoTimer += delta;
        if (_autoTimer < 1.0) return;
        if (_autoSwap && _autoTimer >= _autoSwapDelay) { _autoSwap = false; SwapToNextBot(_slots[0]); }
        if (_autoPress != null)
        {
            foreach (var action in _autoPress.Split(','))
            {
                if (!InputMap.HasAction(action)) continue;
                Input.ActionPress(action);
                GD.Print($"Test: holding '{action}'");
            }
            _autoPress = null;
        }
    }

    private void TickPositionLog(double delta)
    {
        if (!_logPositions || !_isServer) return;
        _logTimer += delta;
        if (_logTimer < 2.0) return;
        _logTimer = 0;
        GD.Print("Positions: " + string.Join("  ", _fairies.Select(f =>
            $"{f.Stats.DisplayName}({f.GlobalPosition.X:0.0}, {f.GlobalPosition.Z:0.0})")));
    }

    // ---------------------------------------------------------------- networking

    /// <summary>Host over the local network / IP (ENet).</summary>
    private void Host()
    {
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateServer(Port, MaxPlayers);
        if (err != Error.Ok) { _status.Text = $"Failed to host: {err}"; return; }
        StartHosting(peer);
        _status.Text = $"Hosting {_level.DisplayName} on port {Port}";
    }

    /// <summary>Join over the local network / IP (ENet).</summary>
    private void Join(string address)
    {
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateClient(address, Port);
        if (err != Error.Ok) { _status.Text = $"Failed to join: {err}"; return; }
        StartJoining(peer, "Connecting...");
    }

    /// <summary>Common hosting setup, whatever the transport (ENet or Steam).</summary>
    private void StartHosting(MultiplayerPeer peer)
    {
        Multiplayer.MultiplayerPeer = peer;
        _localPeer = 1;
        _isServer = true;
        LoadLevel(Levels[_levelPicker.Selected].Id);
        _menu.Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        UpdateRoles();
        HandleFairyRequest(1, (int)ChosenFairy);
    }

    private void StartJoining(MultiplayerPeer peer, string status)
    {
        Multiplayer.MultiplayerPeer = peer;
        _menu.Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _status.Text = status;
    }

    // ---------------------------------------------------------------- Steam

    /// <summary>Host over Steam: create a friends-only lobby; the game starts once it exists.</summary>
    private void HostSteam()
    {
        if (!SteamService.IsReady) { _status.Text = SteamService.InitError; return; }
        _status.Text = "Creating Steam lobby...";
        SteamService.CreateLobby(Levels[_levelPicker.Selected].Id);
    }

    private void OnSteamLobbyCreated(Steamworks.CSteamID lobby)
    {
        var peer = new SteamPeer();
        peer.CreateServer();
        _steamPeer = peer;
        StartHosting(peer);
        DisplayServer.ClipboardSet(lobby.m_SteamID.ToString());
        _status.Text = $"Hosting {_level.DisplayName} on Steam. F2 / Back: invite friends. " +
                       $"Lobby ID {lobby.m_SteamID} (copied to clipboard)";
        ShowBanner("Steam lobby ready: press F2 to invite friends");
    }

    /// <summary>Join a Steam lobby by its ID (fallback when the overlay invite is not available).</summary>
    private void JoinSteamLobby(string text)
    {
        if (!SteamService.IsReady) { _status.Text = SteamService.InitError; return; }
        if (!ulong.TryParse(text.Trim(), out var id)) { _status.Text = "Paste the host's Steam lobby ID in the field first."; return; }
        _status.Text = "Joining Steam lobby...";
        SteamService.JoinLobby(new Steamworks.CSteamID(id));
    }

    /// <summary>A friend's invite was accepted while the game is running.</summary>
    private void OnSteamJoinRequested(Steamworks.CSteamID lobby)
    {
        if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer or SteamPeer) return; // already in a game
        _status.Text = "Joining your friend's Steam lobby...";
        SteamService.JoinLobby(lobby);
    }

    private void OnSteamLobbyJoined(Steamworks.CSteamID lobby, Steamworks.CSteamID host)
    {
        var peer = new SteamPeer();
        peer.CreateClient(host);
        _steamPeer = peer;
        StartJoining(peer, $"Connecting to {SteamService.FriendName(host)} over Steam...");
    }

    private void OnSteamMemberLeft(Steamworks.CSteamID user) => _steamPeer?.OnSteamUserLeft(user);

    private void OnSteamFailed(string message)
    {
        _status.Text = message;
        _menu.Visible = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    public override void _ExitTree()
    {
        SteamService.LobbyCreated -= OnSteamLobbyCreated;
        SteamService.LobbyJoined -= OnSteamLobbyJoined;
        SteamService.JoinRequested -= OnSteamJoinRequested;
        SteamService.MemberLeft -= OnSteamMemberLeft;
        SteamService.Failed -= OnSteamFailed;
    }

    private void OnPeerConnected(long id)
    {
        if (!_isServer) return;
        // The new peer loads the level first (same reliable channel, so later RPCs arrive after it),
        // then gets the world state; it takes a fairy once its level is loaded.
        RpcId(id, nameof(ClientLoadLevel), _levelId);
        RpcId(id, nameof(SyncControllers), _controllers.ToArray());
        RpcId(id, nameof(SyncGrabs), _grabbedBy.ToArray());
        RpcId(id, nameof(SyncBotOrders), _botFollow.ToArray());
    }

    private void OnPeerDisconnected(long id)
    {
        if (!_isServer) return;
        _readyPeers.Remove(id);
        // The leaving player's fairy becomes a bot again (and keeps doing what she was doing);
        // bots that followed them wait in place.
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            if (_controllers[i] == id) Rpc(nameof(SetController), i, 0L);
            if (_botFollow[i] == id) Rpc(nameof(SetBotOrder), i, 0L);
        }
    }

    /// <summary>Client orders a bot fairy to follow them (true) or wait in place (false).</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestBotOrder(int fairy, bool follow) => HandleBotOrder(Multiplayer.GetRemoteSenderId(), fairy, follow);

    /// <summary>Host only. Any player may order any bot.</summary>
    private void HandleBotOrder(long sender, int fairy, bool follow)
    {
        if (!_isServer || fairy < 0 || fairy >= FairyCatalog.Count) return;
        if (_controllers[fairy] != 0 || !_controllers.Contains(sender)) return;
        long leader = follow ? sender : 0;
        if (_botFollow[fairy] != leader) Rpc(nameof(SetBotOrder), fairy, leader);
    }

    private void AskBotOrder(long sender, int fairy, bool follow)
    {
        if (_isServer) HandleBotOrder(sender, fairy, follow);
        else RpcId(1, nameof(RequestBotOrder), fairy, follow);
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

    /// <summary>Updates every bot's name tag ("following Swift" / "waiting").</summary>
    private void RefreshBotStatus()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            int leaderFairy = _botFollow[i] != 0 ? System.Array.IndexOf(_controllers, _botFollow[i]) : -1;
            string status = leaderFairy >= 0 ? $"following {_fairies[leaderFairy].Stats.DisplayName}" : "waiting";
            _fairies[i].SetBotStatus(_botFollow[i], status);
        }
    }

    /// <summary>Host only. Points each following bot at the fairy its leader currently controls.</summary>
    private void AssignFollowTargets()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            FairyCharacter target = null;
            if (_controllers[i] == 0 && _botFollow[i] != 0)
            {
                int leaderFairy = System.Array.IndexOf(_controllers, _botFollow[i]);
                if (leaderFairy >= 0) target = _fairies[leaderFairy];
            }
            _fairies[i].FollowTarget = target;
        }
    }

    /// <summary>Client asks the host for its starting fairy.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestFairy(int requested) => HandleFairyRequest(Multiplayer.GetRemoteSenderId(), requested);

    /// <summary>Client asks the host to swap into a bot fairy.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestSwap(int target) => HandleSwap(Multiplayer.GetRemoteSenderId(), target);

    /// <summary>Client asks the host to grab an object (index) or let go (-1) with its fairy.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestGrab(int fairy, int obj) => HandleGrab(Multiplayer.GetRemoteSenderId(), fairy, obj);

    /// <summary>Host only. Gives the requested fairy if she is a bot, otherwise the first bot fairy.</summary>
    private void HandleFairyRequest(long sender, int requested)
    {
        if (!_isServer || _controllers.Contains(sender)) return;
        int wanted = Mathf.Clamp(requested, 0, FairyCatalog.Count - 1);
        if (_controllers[wanted] != 0)
        {
            wanted = System.Array.IndexOf(_controllers, 0L);
            if (wanted < 0) return; // cannot happen while MaxPlayers == 4
        }
        Rpc(nameof(SetController), wanted, sender);
    }

    /// <summary>Host only. Moves a player into a bot fairy; their old fairy becomes a bot.</summary>
    private void HandleSwap(long sender, int target)
    {
        if (!_isServer || target < 0 || target >= FairyCatalog.Count) return;
        if (_controllers[target] != 0) return; // someone else took her first
        int old = System.Array.IndexOf(_controllers, sender);
        if (old >= 0) Rpc(nameof(SetController), old, 0L);
        Rpc(nameof(SetController), target, sender);
    }

    /// <summary>Host only. Validates that the sender controls the fairy and is close enough.</summary>
    private void HandleGrab(long sender, int fairy, int obj)
    {
        if (!_isServer || fairy < 0 || fairy >= FairyCatalog.Count || _controllers[fairy] != sender) return;
        if (obj >= _objects.Count) return;
        if (obj >= 0)
        {
            var f = _fairies[fairy];
            var o = _objects[obj];
            if (f.GlobalPosition.DistanceTo(o.GlobalPosition) > ReachOf(f, o) + 0.5f) return;
        }
        if (_grabbedBy[fairy] != obj) Rpc(nameof(SetGrab), fairy, obj);
    }

    // The host handles its local players' requests directly (sender = the local slot id);
    // a client sends them over the network (the host sees the client's peer id).
    private void AskToSwap(long sender, int target)
    {
        if (_isServer) HandleSwap(sender, target);
        else RpcId(1, nameof(RequestSwap), target);
    }

    private void AskToGrab(long sender, int fairy, int obj)
    {
        if (_isServer) HandleGrab(sender, fairy, obj);
        else RpcId(1, nameof(RequestGrab), fairy, obj);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetController(int fairy, long peer)
    {
        _controllers[fairy] = peer;
        _fairies[fairy].SetController(peer);
        // A fairy that changes hands starts with no bot order: a freshly parked bot waits in place
        _botFollow[fairy] = 0;
        GD.Print($"{(FairyType)fairy} -> {(peer == 0 ? "bot" : $"peer {peer}")}");
        UpdateRoles();
        RefreshBotStatus();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncControllers(long[] controllers)
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            _controllers[i] = controllers[i];
            _fairies[i].SetController(controllers[i]);
        }
        UpdateRoles();
        RefreshBotStatus();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetGrab(int fairy, int obj)
    {
        ApplyGrab(fairy, obj);
        GD.Print(obj >= 0
            ? $"{(FairyType)fairy} grabs {_objects[obj].DisplayName}"
            : $"{(FairyType)fairy} lets go");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncGrabs(int[] grabs)
    {
        for (int i = 0; i < FairyCatalog.Count; i++) ApplyGrab(i, grabs[i]);
    }

    private void ApplyGrab(int fairy, int obj)
    {
        var f = _fairies[fairy];
        int old = _grabbedBy[fairy];
        if (old >= 0) _objects[old].RemoveCarrier(f);
        _grabbedBy[fairy] = obj;
        f.Carrying = obj >= 0 ? _objects[obj] : null;
        if (obj >= 0) _objects[obj].AddCarrier(f);
    }

    /// <summary>Recomputes who simulates each fairy on this instance and points the camera at ours.</summary>
    private void UpdateRoles()
    {
        // Online / single player: the one local slot is this peer
        if (!_splitScreen) _slots[0].Id = _localPeer;

        var targets = new Dictionary<LocalSlot, FairyCharacter>();
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var fairy = _fairies[i];
            var slot = _slots.FirstOrDefault(s => s.Id != 0 && s.Id == _controllers[i]);
            if (slot != null)
            {
                fairy.Role = ControlRole.LocalPlayer;
                targets[slot] = fairy;
            }
            else if (_isServer && _controllers[i] == 0)
            {
                fairy.Role = ControlRole.Bot;
            }
            else
            {
                fairy.Role = ControlRole.Remote;
            }
            fairy.Rig = slot?.Rig;
            fairy.Controls = slot?.Controls;
        }
        foreach (var slot in _slots)
        {
            slot.Rig.LocalPeer = slot.Id;
            slot.Rig.SetTarget(targets.GetValueOrDefault(slot));
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Escape frees the mouse; clicking the game window captures it again
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        else if (@event is InputEventMouseButton { Pressed: true } && !_menu.Visible)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
    }

    // ---------------------------------------------------------------- local input: swap and grab

    private void HandleSwapInput(LocalSlot slot)
    {
        if (slot.Rig.Target == null) return;

        if (slot.Controls.Consume(GameAction.Swap) && slot.Rig.Highlighted != null)
            AskToSwap(slot.Id, (int)slot.Rig.Highlighted.Fairy);
        else if (slot.Controls.Consume(GameAction.SwapCycle))
            SwapToNextBot(slot);
    }

    private void HandleBotOrderInput(LocalSlot slot)
    {
        if (slot.Rig.Target == null) return;

        if (slot.Controls.Consume(GameAction.BotToggle) && slot.Rig.Highlighted != null)
        {
            var bot = slot.Rig.Highlighted;
            AskBotOrder(slot.Id, (int)bot.Fairy, bot.FollowPeer != slot.Id);
        }
        bool followAll = slot.Controls.Consume(GameAction.BotsFollowAll);
        bool waitAll = slot.Controls.Consume(GameAction.BotsWaitAll);
        if (followAll || waitAll)
        {
            for (int i = 0; i < FairyCatalog.Count; i++)
                if (_controllers[i] == 0) AskBotOrder(slot.Id, i, followAll);
        }
    }

    /// <summary>Fallback swap: the next bot fairy after the current one.</summary>
    private void SwapToNextBot(LocalSlot slot)
    {
        if (slot.Rig.Target == null) return;
        int current = (int)slot.Rig.Target.Fairy;
        for (int step = 1; step < FairyCatalog.Count; step++)
        {
            int next = (current + step) % FairyCatalog.Count;
            if (_controllers[next] == 0) { AskToSwap(slot.Id, next); return; }
        }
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

    /// <summary>
    /// Grab is held: pressing grabs the nearest object, releasing lets go. Heavy can also use her
    /// magic button, since her flower magic is strength. Swapping away while holding keeps the
    /// old fairy holding (she becomes a parked bot); only the player's current fairy is released.
    /// </summary>
    private void HandleGrabInput(LocalSlot slot)
    {
        var me = slot.Rig.Target;
        if (me == null) return;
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

        slot.Rig.ContextHint = BuildHint(me, idx);
    }

    private string BuildHint(FairyCharacter me, int idx)
    {
        if (_grabbedBy[idx] >= 0)
        {
            var o = _objects[_grabbedBy[idx]];
            return o.IsLifted
                ? $"Carrying {o.DisplayName}. Release to drop it."
                : $"Too heavy: strength {o.Strength}/{o.Weight}. Ask for help!";
        }

        int near = NearestObjectInReach(me);
        if (near >= 0)
        {
            var o = _objects[near];
            return me.Fairy == FairyType.Heavy
                ? $"Hold LMB / RT (or F / X): lift {o.DisplayName} (weight {o.Weight}, your strength {me.Stats.Strength})"
                : $"Hold F / X: help carry {o.DisplayName} (+{me.Stats.Strength} strength, weight {o.Weight})";
        }

        return me.Fairy switch
        {
            FairyType.Small => "Hold LMB / RT: send your animal swarm where you aim",
            FairyType.Swift => "Aim at a seed and hold LMB / RT: make it grow",
            FairyType.Lantern => "Hold LMB / RT: shine and reveal hidden paths",
            _ => "",
        };
    }

    // ---------------------------------------------------------------- simulation

    public override void _PhysicsProcess(double delta)
    {
        if (_level == null) return;

        // Every peer tracks checkpoints itself, since each one respawns the fairies it simulates
        UpdateCheckpoints();

        // The rest runs on the host only. Skip while offline or still connecting.
        var peer = Multiplayer.MultiplayerPeer;
        if (peer == null || peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected) return;
        if (!_isServer) return;
        float dt = (float)delta;

        AssignFollowTargets();
        SimulateMagic(dt);
        ReleaseOverstretchedGrabs();
    }

    /// <summary>Host only. Applies each fairy's replicated magic state to the world.</summary>
    private void SimulateMagic(float dt)
    {
        // Small: the swarm flies to her aim point (limited range), or rests with her
        var small = Fairy(FairyType.Small);
        var home = small.GlobalPosition + Vector3.Up * small.BodyHeight;
        var aim = small.MagicAim;
        if (home.DistanceTo(aim) > SwarmRange) aim = home + (aim - home).Normalized() * SwarmRange;
        _swarm.Steer(small.MagicActive ? aim : home, small.MagicActive, dt);

        // Swift: grows the seed she is aiming at, if it is within range
        var swift = Fairy(FairyType.Swift);
        if (swift.MagicActive)
        {
            foreach (var plant in _plants)
            {
                bool aimed = new Vector2(swift.MagicAim.X - plant.GlobalPosition.X, swift.MagicAim.Z - plant.GlobalPosition.Z).Length() < PlantAimRadius;
                bool inRange = swift.GlobalPosition.DistanceTo(plant.GlobalPosition) < PlantCastRange;
                if (aimed && inRange) plant.Grow(dt);
            }
        }

        // Lantern: her light reveals hidden platforms around her
        var lantern = Fairy(FairyType.Lantern);
        foreach (var platform in _hidden)
        {
            platform.Revealed = lantern.MagicActive &&
                                lantern.GlobalPosition.DistanceTo(platform.GlobalPosition) < LanternRevealRadius;
        }
    }

    /// <summary>Host only. A carrier who walks away from a stuck object lets go.</summary>
    private void ReleaseOverstretchedGrabs()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            int obj = _grabbedBy[i];
            if (obj < 0) continue;
            var f = _fairies[i];
            var o = _objects[obj];
            if (f.GlobalPosition.DistanceTo(o.GlobalPosition) > ReachOf(f, o) + GrabBreakSlack)
                Rpc(nameof(SetGrab), i, -1);
        }
    }

    /// <summary>The highest-order checkpoint any fairy has reached becomes everyone's respawn point.</summary>
    private void UpdateCheckpoints()
    {
        foreach (var checkpoint in _checkpoints)
        {
            if (checkpoint.Order <= _respawnOrder || !checkpoint.HasFairyInside) continue;
            checkpoint.Activate();
            _respawnOrder = checkpoint.Order;
            SetRespawnPoint(checkpoint.GlobalPosition);
            ShowBanner("Checkpoint reached");
        }
    }

    private void SetRespawnPoint(Vector3 point)
    {
        foreach (var fairy in _fairies) fairy.RespawnPoint = point;
    }

    public override void _Process(double delta)
    {
        SteamService.RunCallbacks();
        if (Input.IsActionJustPressed(InputSetup.InviteFriends)) SteamService.OpenInviteDialog();

        // Test shortcuts first, so an injected press counts as "just pressed" this frame
        TickTestShortcuts(delta);
        TickPositionLog(delta);
        TickPhoto(delta);
        _rig.MicStatus = _splitScreen ? "" : _voice.IsTalking
            ? "Mic: talking"
            : _voice.OpenMic ? "Mic: open (M / D-pad left to switch to push-to-talk)" : "Mic: hold T / L3 to talk (M: open mic)";

        foreach (var slot in _slots)
        {
            slot.Controls.Update();
            HandleSwapInput(slot);
            HandleBotOrderInput(slot);
            HandleGrabInput(slot);
        }
    }

    // ---------------------------------------------------------------- local split-screen

    /// <summary>One local player: their controls and their camera/HUD. Id = the controller id used in _controllers.</summary>
    private sealed class LocalSlot
    {
        public long Id;
        public PlayerInput Controls;
        public CameraRig Rig;
    }

    /// <summary>
    /// Offline local co-op for 2 to 4 players on one machine. Each player gets a viewport, a camera
    /// and their own device: gamepads first; if there are not enough, player 1 uses keyboard + mouse.
    /// The game runs as its own host with no network; local players use controller ids 1 to 4.
    /// </summary>
    private void StartSplitScreen(int players)
    {
        players = Mathf.Clamp(players, 1, 4);
        _splitScreen = true;
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        _localPeer = 1;
        _isServer = true;
        LoadLevel(Levels[_levelPicker.Selected].Id);

        // Devices: all gamepads if there are enough, otherwise keyboard + mouse for player 1
        var pads = Input.GetConnectedJoypads();
        var devices = new List<PlayerInput>();
        bool keyboardFirst = pads.Count < players;
        if (keyboardFirst) devices.Add(new KeyboardMouseInput());
        foreach (var pad in pads)
            if (devices.Count < players) devices.Add(new JoypadInput(pad));
        while (devices.Count < players) devices.Add(new NoInput());

        // The single-player camera is replaced by one camera per viewport
        _slots.Clear();
        _rig.QueueFree();

        var layer = new CanvasLayer { Name = "SplitScreen", Layer = -1 };
        AddChild(layer);
        var grid = new GridContainer { Columns = players == 1 ? 1 : 2 };
        grid.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        layer.AddChild(grid);

        for (int i = 0; i < players; i++)
        {
            var container = new SubViewportContainer
            {
                Stretch = true,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            };
            grid.AddChild(container);
            var viewport = new SubViewport { Name = $"FairyCharacter{i + 1}View", AudioListenerEnable3D = i == 0 };
            container.AddChild(viewport);

            var rig = new CameraRig { Name = "CameraRig", Controls = devices[i], PlayerLabel = $"P{i + 1}: {devices[i].DeviceName}" };
            viewport.AddChild(rig);
            _slots.Add(new LocalSlot { Id = i + 1, Controls = devices[i], Rig = rig });
        }
        if (players == 3)
        {
            // Fill the fourth quarter so the layout stays a clean 2x2 grid
            grid.AddChild(new ColorRect
            {
                Color = new Color(0.08f, 0.1f, 0.08f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            });
        }
        _rig = _slots[0].Rig;

        // Each local player takes a fairy, in order
        for (int i = 0; i < players; i++) HandleFairyRequest(_slots[i].Id, ((int)ChosenFairy + i) % FairyCatalog.Count);
        UpdateRoles();

        _menu.Visible = false;
        if (keyboardFirst) Input.MouseMode = Input.MouseModeEnum.Captured;
        _status.Text = $"Local split-screen: {players} players on {_level.DisplayName}";
        GD.Print($"Split-screen started: {string.Join(", ", devices.Select((d, i) => $"P{i + 1} {d.DeviceName}"))}");
    }

    // ---------------------------------------------------------------- levels

    private static readonly (string Id, string Name)[] Levels =
    {
        ("caatinga", "Caatinga (first area)"),
        ("test", "Test course"),
    };

    /// <summary>
    /// Instantiates a level under Main (always named "Level", so node paths match on every peer)
    /// and collects its puzzle elements by type. Tree order is the same everywhere, so list
    /// indexes (used in RPCs) match too.
    /// </summary>
    private void LoadLevel(string id)
    {
        if (_level != null)
        {
            RemoveChild(_level);
            _level.QueueFree();
        }
        _objects.Clear(); _plants.Clear(); _hidden.Clear(); _doors.Clear(); _checkpoints.Clear(); _sprouts.Clear();

        _levelId = id;
        _level = id == "test"
            ? new TestCourse()
            : GD.Load<PackedScene>("res://Levels/Caatinga.tscn").Instantiate<Level>();
        _level.Name = "Level";
        AddChild(_level);
        Collect(_level);

        foreach (var obj in _objects) obj.Simulate = _isServer;
        foreach (var door in _doors) door.Simulate = _isServer;
        foreach (var sprout in _sprouts)
        {
            sprout.Simulate = _isServer;
            sprout.Collected += () =>
            {
                ShowBanner($"Sprout collected! The {_level.DisplayName} blooms again.");
                _level.Restore();
            };
        }

        _respawnOrder = 0;
        SetRespawnPoint(_level.SpawnPoint);
        if (_isServer)
        {
            for (int i = 0; i < FairyCatalog.Count; i++)
                _fairies[i].GlobalPosition = _level.SpawnPoint + new Vector3(i * 1.6f - 2.4f, 0.1f, 0);
        }
        GD.Print($"Loaded level {_level.DisplayName}: {_objects.Count} objects, {_doors.Count} doors, {_checkpoints.Count} checkpoints");
    }

    private void Collect(Node node)
    {
        switch (node)
        {
            case HeavyObject o: _objects.Add(o); break;
            case GrowPlant p: _plants.Add(p); break;
            case HiddenPlatform h: _hidden.Add(h); break;
            case Door d: _doors.Add(d); break;
            case Checkpoint c: _checkpoints.Add(c); break;
            case Sprout s: _sprouts.Add(s); break;
        }
        foreach (var child in node.GetChildren()) Collect(child);
    }

    /// <summary>Host tells a joining client which level to load.</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ClientLoadLevel(string id)
    {
        LoadLevel(id);
        _status.Text = $"Playing {_level.DisplayName}";
        RpcId(1, nameof(LevelReady));
        RpcId(1, nameof(RequestFairy), (int)ChosenFairy);
    }

    /// <summary>Client tells the host its level is loaded, so level objects start replicating to it.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void LevelReady()
    {
        if (_isServer) _readyPeers.Add(Multiplayer.GetRemoteSenderId());
    }

    private void ShowBanner(string text)
    {
        _banner.Text = text;
        _banner.Modulate = Colors.White;
        var tween = CreateTween();
        tween.TweenInterval(3.0);
        tween.TweenProperty(_banner, "modulate:a", 0f, 1.5);
    }

    // ---------------------------------------------------------------- setup

    private void SpawnFairies()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var fairy = new FairyCharacter
            {
                Name = ((FairyType)i).ToString(),
                Fairy = (FairyType)i,
                Position = new Vector3(i * 2f - 3f, -50f, 8f), // parked out of sight until a level places them
            };
            _players.AddChild(fairy);
            _fairies[i] = fairy;
        }
    }

    private void BuildMenu()
    {
        var layer = new CanvasLayer();
        AddChild(layer);

        _status = new Label { Position = new Vector2(12, 8) };
        layer.AddChild(_status);

        _banner = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(1, 1, 1, 0),
        };
        _banner.AddThemeFontSizeOverride("font_size", 36);
        _banner.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _banner.OffsetLeft = -500; _banner.OffsetRight = 500;
        _banner.OffsetTop = 80; _banner.OffsetBottom = 130;
        layer.AddChild(_banner);

        _menu = new VBoxContainer { Position = new Vector2(12, 40) };
        layer.AddChild(_menu);

        _menu.AddChild(new Label { Text = "Level (host):" });
        _levelPicker = new OptionButton();
        foreach (var (_, name) in Levels) _levelPicker.AddItem(name);
        _menu.AddChild(_levelPicker);

        _menu.AddChild(new Label { Text = "Starting fairy:" });
        _fairyPicker = new OptionButton();
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var stats = FairyCatalog.Get((FairyType)i);
            _fairyPicker.AddItem($"{stats.DisplayName} ({stats.Flower})", i);
        }
        _menu.AddChild(_fairyPicker);

        // Local split-screen (offline, one device per player)
        _menu.AddChild(new HSeparator());
        var splitRow = new HBoxContainer();
        _splitPicker = new OptionButton();
        for (int n = 2; n <= 4; n++) _splitPicker.AddItem($"{n} players");
        splitRow.AddChild(_splitPicker);
        var playLocal = new Button { Text = "Play local split-screen" };
        playLocal.Pressed += () => StartSplitScreen(_splitPicker.Selected + 2);
        splitRow.AddChild(playLocal);
        _menu.AddChild(splitRow);
        _menu.AddChild(new Label
        {
            Text = $"Gamepads connected: {Input.GetConnectedJoypads().Count} (player 1 uses keyboard + mouse if there are not enough)",
        });

        // Online over Steam (friends-only lobby, invites, no port forwarding)
        _menu.AddChild(new HSeparator());
        _steamLabel = new Label();
        _menu.AddChild(_steamLabel);
        var hostSteam = new Button { Text = "Host on Steam (friends)" };
        hostSteam.Pressed += HostSteam;
        _menu.AddChild(hostSteam);

        // Local network / direct IP (ENet)
        _menu.AddChild(new HSeparator());
        var host = new Button { Text = "Host on LAN / IP" };
        host.Pressed += Host;
        _menu.AddChild(host);

        _menu.AddChild(new Label { Text = "IP address or Steam lobby ID:" });
        _ip = new LineEdit { Text = "127.0.0.1", CustomMinimumSize = new Vector2(260, 0) };
        _menu.AddChild(_ip);

        var join = new Button { Text = "Join by IP" };
        join.Pressed += () => Join(_ip.Text.Trim());
        _menu.AddChild(join);
        var joinSteam = new Button { Text = "Join Steam lobby ID" };
        joinSteam.Pressed += () => JoinSteamLobby(_ip.Text);
        _menu.AddChild(joinSteam);

        _status.Text = "WASD / left stick: move. Mouse / right stick: camera. Space / A: jump, again in the air and hold to fly. " +
                       "LMB / RT: flower magic (hold). F / X: grab (hold). E / Y: swap to the fairy you aim at. Q / LB: next free fairy. " +
                       "C / B: aimed bot follows or waits. Z / D-pad up: all bots follow. V / D-pad down: all bots wait. Esc: free mouse.";
    }
}

