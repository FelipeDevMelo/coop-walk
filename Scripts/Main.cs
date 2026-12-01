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

    private readonly List<Area3D> _plates = new();
    private readonly Dictionary<Area3D, StandardMaterial3D> _plateMats = new();
    private StaticBody3D _door;
    private bool _doorOpen;

    // Fairy control: _controllers[i] is the peer id driving fairy i, or 0 for a bot
    private readonly Player[] _fairies = new Player[Fairies.Count];
    private readonly long[] _controllers = new long[Fairies.Count];
    private long _localPeer; // 0 while offline
    private bool _isServer;

    // Bot orders: _botFollow[i] is the peer id bot fairy i follows, or 0 to wait in place
    private readonly long[] _botFollow = new long[Fairies.Count];

    // Magic world objects
    private readonly List<HeavyObject> _objects = new();
    private readonly int[] _grabbedBy = Enumerable.Repeat(-1, Fairies.Count).ToArray(); // object index per fairy
    private readonly List<GrowPlant> _plants = new();
    private readonly List<HiddenPlatform> _hidden = new();
    private Swarm _swarm;

    private Node3D _players;
    private CameraRig _rig;
    private Control _menu;
    private Label _status;
    private LineEdit _ip;
    private OptionButton _fairyPicker;

    private FairyType ChosenFairy => (FairyType)_fairyPicker.Selected;
    private Player Fairy(FairyType type) => _fairies[(int)type];

    public override void _Ready()
    {
        InputSetup.Register();
        BuildWorld();
        SpawnFairies();
        _rig = new CameraRig { Name = "CameraRig" };
        AddChild(_rig);
        BuildMenu();

        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectedToServer += () =>
        {
            _localPeer = Multiplayer.GetUniqueId();
            _isServer = false;
            _status.Text = "Connected!";
            UpdateRoles();
            RpcId(1, nameof(RequestFairy), (int)ChosenFairy);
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
            Input.MouseMode = Input.MouseModeEnum.Visible;
            GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
        };

        ParseTestArgs();
    }

    // ---------------------------------------------------------------- testing shortcuts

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
        }
        foreach (var arg in args)
        {
            if (arg == "--host") Host();
            else if (arg.StartsWith("--join=")) Join(arg.Substring(7));
        }
    }

    private void TickTestShortcuts(double delta)
    {
        if (_rig.Target == null || (!_autoSwap && _autoPress == null)) return;
        _autoTimer += delta;
        if (_autoTimer < 1.0) return;
        if (_autoSwap && _autoTimer >= _autoSwapDelay) { _autoSwap = false; SwapToNextBot(); }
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

    private void Host()
    {
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateServer(Port, MaxPlayers);
        if (err != Error.Ok) { _status.Text = $"Failed to host: {err}"; return; }
        Multiplayer.MultiplayerPeer = peer;
        _localPeer = 1;
        _isServer = true;
        foreach (var obj in _objects) obj.Simulate = true;
        _menu.Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _status.Text = $"Hosting on port {Port}";
        UpdateRoles();
        HandleFairyRequest(1, (int)ChosenFairy);
    }

    private void Join(string address)
    {
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateClient(address, Port);
        if (err != Error.Ok) { _status.Text = $"Failed to join: {err}"; return; }
        Multiplayer.MultiplayerPeer = peer;
        _menu.Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _status.Text = "Connecting...";
    }

    private void OnPeerConnected(long id)
    {
        if (!_isServer) return;
        // The new peer gets the world state now; it takes a fairy once it tells us which one it wants.
        RpcId(id, nameof(SetDoor), _doorOpen);
        RpcId(id, nameof(SyncControllers), _controllers.ToArray());
        RpcId(id, nameof(SyncGrabs), _grabbedBy.ToArray());
        RpcId(id, nameof(SyncBotOrders), _botFollow.ToArray());
    }

    private void OnPeerDisconnected(long id)
    {
        if (!_isServer) return;
        // The leaving player's fairy becomes a bot again (and keeps doing what she was doing);
        // bots that followed them wait in place.
        for (int i = 0; i < Fairies.Count; i++)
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
        if (!_isServer || fairy < 0 || fairy >= Fairies.Count) return;
        if (_controllers[fairy] != 0 || !_controllers.Contains(sender)) return;
        long leader = follow ? sender : 0;
        if (_botFollow[fairy] != leader) Rpc(nameof(SetBotOrder), fairy, leader);
    }

    private void AskBotOrder(int fairy, bool follow)
    {
        if (_isServer) HandleBotOrder(1, fairy, follow);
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
        for (int i = 0; i < Fairies.Count; i++) _botFollow[i] = orders[i];
        RefreshBotStatus();
    }

    /// <summary>Updates every bot's name tag ("following Swift" / "waiting").</summary>
    private void RefreshBotStatus()
    {
        for (int i = 0; i < Fairies.Count; i++)
        {
            int leaderFairy = _botFollow[i] != 0 ? System.Array.IndexOf(_controllers, _botFollow[i]) : -1;
            string status = leaderFairy >= 0 ? $"following {_fairies[leaderFairy].Stats.DisplayName}" : "waiting";
            _fairies[i].SetBotStatus(_botFollow[i], status);
        }
    }

    /// <summary>Host only. Points each following bot at the fairy its leader currently controls.</summary>
    private void AssignFollowTargets()
    {
        for (int i = 0; i < Fairies.Count; i++)
        {
            Player target = null;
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
        int wanted = Mathf.Clamp(requested, 0, Fairies.Count - 1);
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
        if (!_isServer || target < 0 || target >= Fairies.Count) return;
        if (_controllers[target] != 0) return; // someone else took her first
        int old = System.Array.IndexOf(_controllers, sender);
        if (old >= 0) Rpc(nameof(SetController), old, 0L);
        Rpc(nameof(SetController), target, sender);
    }

    /// <summary>Host only. Validates that the sender controls the fairy and is close enough.</summary>
    private void HandleGrab(long sender, int fairy, int obj)
    {
        if (!_isServer || fairy < 0 || fairy >= Fairies.Count || _controllers[fairy] != sender) return;
        if (obj >= _objects.Count) return;
        if (obj >= 0)
        {
            var f = _fairies[fairy];
            var o = _objects[obj];
            if (f.GlobalPosition.DistanceTo(o.GlobalPosition) > ReachOf(f, o) + 0.5f) return;
        }
        if (_grabbedBy[fairy] != obj) Rpc(nameof(SetGrab), fairy, obj);
    }

    private void AskToSwap(int target)
    {
        if (_isServer) HandleSwap(1, target);
        else RpcId(1, nameof(RequestSwap), target);
    }

    private void AskToGrab(int fairy, int obj)
    {
        if (_isServer) HandleGrab(1, fairy, obj);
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
        for (int i = 0; i < Fairies.Count; i++)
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
        for (int i = 0; i < Fairies.Count; i++) ApplyGrab(i, grabs[i]);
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
        Player mine = null;
        for (int i = 0; i < Fairies.Count; i++)
        {
            var fairy = _fairies[i];
            if (_localPeer != 0 && _controllers[i] == _localPeer)
            {
                fairy.Role = ControlRole.LocalPlayer;
                mine = fairy;
            }
            else if (_isServer && _controllers[i] == 0)
            {
                fairy.Role = ControlRole.Bot;
            }
            else
            {
                fairy.Role = ControlRole.Remote;
            }
            fairy.Rig = fairy == mine ? _rig : null;
        }
        _rig.LocalPeer = _localPeer;
        _rig.SetTarget(mine);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetDoor(bool open)
    {
        _doorOpen = open;
        var tween = CreateTween();
        tween.TweenProperty(_door, "position:y", open ? 6f : 2f, 0.6);
        _door.GetNode<CollisionShape3D>("Shape").SetDeferred("disabled", open);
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

    private void HandleSwapInput()
    {
        if (_rig.Target == null) return;

        if (Input.IsActionJustPressed(InputSetup.Swap) && _rig.Highlighted != null)
            AskToSwap((int)_rig.Highlighted.Fairy);
        else if (Input.IsActionJustPressed(InputSetup.SwapCycle))
            SwapToNextBot();
    }

    private void HandleBotOrderInput()
    {
        if (_rig.Target == null) return;

        if (Input.IsActionJustPressed(InputSetup.BotToggle) && _rig.Highlighted != null)
        {
            var bot = _rig.Highlighted;
            AskBotOrder((int)bot.Fairy, bot.FollowPeer != _localPeer);
        }
        else if (Input.IsActionJustPressed(InputSetup.BotsFollowAll) || Input.IsActionJustPressed(InputSetup.BotsWaitAll))
        {
            bool follow = Input.IsActionJustPressed(InputSetup.BotsFollowAll);
            for (int i = 0; i < Fairies.Count; i++)
                if (_controllers[i] == 0) AskBotOrder(i, follow);
        }
    }

    /// <summary>Fallback swap: the next bot fairy after the current one.</summary>
    private void SwapToNextBot()
    {
        int current = (int)_rig.Target.Fairy;
        for (int step = 1; step < Fairies.Count; step++)
        {
            int next = (current + step) % Fairies.Count;
            if (_controllers[next] == 0) { AskToSwap(next); return; }
        }
    }

    private static float ReachOf(Player f, HeavyObject o) => o.Size / 2 + f.Radius + GrabReach;

    private int NearestObjectInReach(Player f)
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
    private void HandleGrabInput()
    {
        var me = _rig.Target;
        if (me == null) return;
        int idx = (int)me.Fairy;
        bool isHeavy = me.Fairy == FairyType.Heavy;

        bool pressed = Input.IsActionJustPressed(InputSetup.Grab) ||
                       (isHeavy && Input.IsActionJustPressed(InputSetup.Magic));
        bool held = Input.IsActionPressed(InputSetup.Grab) ||
                    (isHeavy && Input.IsActionPressed(InputSetup.Magic));

        if (pressed && _grabbedBy[idx] < 0)
        {
            int obj = NearestObjectInReach(me);
            if (obj >= 0) AskToGrab(idx, obj);
        }
        else if (!held && _grabbedBy[idx] >= 0)
        {
            AskToGrab(idx, -1);
        }

        _rig.ContextHint = BuildHint(me, idx);
    }

    private string BuildHint(Player me, int idx)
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

    // ---------------------------------------------------------------- host simulation

    private static bool IsPressed(Area3D plate) =>
        plate.GetOverlappingBodies().Any(b => b is Player || b is HeavyObject);

    public override void _PhysicsProcess(double delta)
    {
        // Skip while offline or still connecting (unique id is not available yet)
        var peer = Multiplayer.MultiplayerPeer;
        if (peer == null || peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected) return;
        if (!_isServer) return;
        float dt = (float)delta;

        AssignFollowTargets();
        SimulateMagic(dt);
        ReleaseOverstretchedGrabs();

        bool shouldOpen = _plates.All(IsPressed);
        if (shouldOpen != _doorOpen) Rpc(nameof(SetDoor), shouldOpen);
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
        for (int i = 0; i < Fairies.Count; i++)
        {
            int obj = _grabbedBy[i];
            if (obj < 0) continue;
            var f = _fairies[i];
            var o = _objects[obj];
            if (f.GlobalPosition.DistanceTo(o.GlobalPosition) > ReachOf(f, o) + GrabBreakSlack)
                Rpc(nameof(SetGrab), i, -1);
        }
    }

    public override void _Process(double delta)
    {
        // Test shortcuts first, so an injected press counts as "just pressed" this frame
        TickTestShortcuts(delta);
        TickPositionLog(delta);
        HandleSwapInput();
        HandleBotOrderInput();
        HandleGrabInput();
        foreach (var plate in _plates)
            _plateMats[plate].AlbedoColor = IsPressed(plate) ? Colors.LimeGreen : Colors.OrangeRed;
    }

    // ---------------------------------------------------------------- world

    private void SpawnFairies()
    {
        for (int i = 0; i < Fairies.Count; i++)
        {
            var fairy = new Player
            {
                Name = ((FairyType)i).ToString(),
                Fairy = (FairyType)i,
                Position = new Vector3(i * 2f - 3f, 0.1f, 8f),
            };
            _players.AddChild(fairy);
            _fairies[i] = fairy;
        }
    }

    private StaticBody3D MakeBox(string name, Vector3 pos, Vector3 size, Color color)
    {
        var body = new StaticBody3D { Name = name, Position = pos };
        body.AddChild(new CollisionShape3D { Name = "Shape", Shape = new BoxShape3D { Size = size } });
        body.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color },
        });
        AddChild(body);
        return body;
    }

    private void AddSign(string text, Vector3 pos)
    {
        AddChild(new Label3D
        {
            Text = text,
            FontSize = 64,
            PixelSize = 0.01f,
            Position = pos,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        });
    }

    private void BuildWorld()
    {
        _players = new Node3D { Name = "Players" };
        AddChild(_players);

        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55, 35, 0), ShadowEnabled = true });
        var env = new Godot.Environment
        {
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White,
            AmbientLightEnergy = 0.4f,
        };
        AddChild(new WorldEnvironment { Environment = env });

        // 40x40 floor and a wall with a 4m gap (where the door sits)
        MakeBox("Floor", new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), new Color(0.45f, 0.65f, 0.4f));
        var wallColor = new Color(0.7f, 0.65f, 0.6f);
        MakeBox("WallL", new Vector3(-11, 2, -12), new Vector3(18, 4, 0.5f), wallColor);
        MakeBox("WallR", new Vector3(11, 2, -12), new Vector3(18, 4, 0.5f), wallColor);
        _door = MakeBox("Door", new Vector3(0, 2, -12), new Vector3(4, 4, 0.5f), new Color(0.55f, 0.3f, 0.15f));

        // Two widely separated plates: players (or stones, or parked bot fairies) must hold both
        foreach (var x in new[] { -8f, 8f })
        {
            var plate = new Area3D { Position = new Vector3(x, 0.1f, 0) };
            plate.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.5f, 0.4f, 2.5f) } });
            var mat = new StandardMaterial3D { AlbedoColor = Colors.OrangeRed };
            plate.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.5f, 0.2f, 2.5f) }, MaterialOverride = mat });
            AddChild(plate);
            _plates.Add(plate);
            _plateMats[plate] = mat;
        }

        // Fairy test course: a low tunnel only Small fits through, and two ledges to compare flight heights
        var testColor = new Color(0.5f, 0.45f, 0.55f);
        MakeBox("TunnelRoof", new Vector3(-15, 1.55f, 4), new Vector3(3, 0.5f, 6), testColor);
        MakeBox("TunnelWallL", new Vector3(-16.75f, 0.65f, 4), new Vector3(0.5f, 1.3f, 6), testColor);
        MakeBox("TunnelWallR", new Vector3(-13.25f, 0.65f, 4), new Vector3(0.5f, 1.3f, 6), testColor);
        MakeBox("LedgeLow", new Vector3(15, 1.5f, 6), new Vector3(4, 3, 4), testColor);
        MakeBox("LedgeHigh", new Vector3(15, 3f, 0), new Vector3(4, 6, 4), testColor);
        AddSign("Small only", new Vector3(-15, 2.6f, 7.5f));
        AddSign("3 m ledge", new Vector3(15, 3.8f, 8.5f));
        AddSign("6 m ledge", new Vector3(15, 6.8f, 0));

        BuildMagicStations();

        // Reward behind the door
        AddChild(new Label3D
        {
            Text = "You did it!",
            FontSize = 128,
            PixelSize = 0.02f,
            Position = new Vector3(0, 2.5f, -17),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        });
    }

    /// <summary>One small test station per flower magic. Names are fixed so every peer builds the same tree.</summary>
    private void BuildMagicStations()
    {
        // Heavy: stones she lifts alone (weight 3) and a boulder that needs her plus one helper (weight 4).
        // Stones also hold pressure plates down.
        AddObject("StoneA", "Stone", 3, 1.2f, new Vector3(-3, 0.6f, 6));
        AddObject("StoneB", "Stone", 3, 1.2f, new Vector3(5, 0.6f, 3));
        AddObject("Boulder", "Boulder", 4, 1.8f, new Vector3(0, 0.9f, 2));

        // Small: a flower locked in a cage; only her swarm can pass through the bars
        var cageColor = new Color(0.4f, 0.35f, 0.3f);
        var c = new Vector3(-6, 0, -6);
        MakeBox("CageN", c + new Vector3(0, 1.25f, -1.4f), new Vector3(3, 2.5f, 0.2f), cageColor);
        MakeBox("CageS", c + new Vector3(0, 1.25f, 1.4f), new Vector3(3, 2.5f, 0.2f), cageColor);
        MakeBox("CageW", c + new Vector3(-1.4f, 1.25f, 0), new Vector3(0.2f, 2.5f, 3), cageColor);
        MakeBox("CageE", c + new Vector3(1.4f, 1.25f, 0), new Vector3(0.2f, 2.5f, 3), cageColor);
        MakeBox("CageRoof", c + new Vector3(0, 2.6f, 0), new Vector3(3, 0.2f, 3), cageColor);
        AddChild(new FlowerSwitch { Name = "CagedFlower", Position = c + new Vector3(0, 0.6f, 0) });
        _swarm = new Swarm { Name = "Swarm", Position = new Vector3(0, -20, 0) };
        AddChild(_swarm);

        // Swift: a seed next to the 6 m ledge; grown, it lets anyone climb up
        var plant = new GrowPlant { Name = "SeedA", Position = new Vector3(19, 0, 0) };
        AddChild(plant);
        _plants.Add(plant);

        // Lantern: a hidden staircase of platforms leading up to the 6 m ledge
        var steps = new[]
        {
            new Vector3(7, 1.4f, 4), new Vector3(8.5f, 2.8f, 3), new Vector3(10, 4.2f, 2), new Vector3(11.6f, 5.6f, 1),
        };
        for (int i = 0; i < steps.Length; i++)
        {
            var platform = new HiddenPlatform { Name = $"HiddenStep{i}", Position = steps[i] };
            AddChild(platform);
            _hidden.Add(platform);
        }
        AddSign("Lantern: hidden path", new Vector3(7, 2.4f, 5));
    }

    private void AddObject(string name, string displayName, int weight, float size, Vector3 pos)
    {
        var obj = new HeavyObject
        {
            Name = name,
            DisplayName = displayName,
            Weight = weight,
            Size = size,
            Position = pos,
        };
        AddChild(obj);
        _objects.Add(obj);
    }

    private void BuildMenu()
    {
        var layer = new CanvasLayer();
        AddChild(layer);

        _status = new Label { Position = new Vector2(12, 8) };
        layer.AddChild(_status);

        _menu = new VBoxContainer { Position = new Vector2(12, 40) };
        layer.AddChild(_menu);

        _menu.AddChild(new Label { Text = "Starting fairy:" });
        _fairyPicker = new OptionButton();
        for (int i = 0; i < Fairies.Count; i++)
        {
            var stats = Fairies.Get((FairyType)i);
            _fairyPicker.AddItem($"{stats.DisplayName} ({stats.Flower})", i);
        }
        _menu.AddChild(_fairyPicker);

        var host = new Button { Text = "Host" };
        host.Pressed += Host;
        _menu.AddChild(host);

        _ip = new LineEdit { Text = "127.0.0.1", CustomMinimumSize = new Vector2(180, 0) };
        _menu.AddChild(_ip);

        var join = new Button { Text = "Join" };
        join.Pressed += () => Join(_ip.Text.Trim());
        _menu.AddChild(join);

        _status.Text = "WASD / left stick: move. Mouse / right stick: camera. Space / A: jump, again in the air and hold to fly. " +
                       "LMB / RT: flower magic (hold). F / X: grab (hold). E / Y: swap to the fairy you aim at. Q / LB: next free fairy. " +
                       "C / B: aimed bot follows or waits. Z / D-pad up: all bots follow. V / D-pad down: all bots wait. Esc: free mouse.";
    }
}
