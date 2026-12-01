using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk;

/// <summary>
/// Main scene: network menu, prototype world, fairy control and puzzle logic.
/// All four fairies always exist. Each one is controlled by a player or by a bot (simulated by the host).
/// Players can swap into a bot fairy at any time; the host validates every control change.
/// Puzzle: two distant plates must be pressed AT THE SAME TIME to open the door (bots count, so a
/// player can leave a fairy standing on a plate and swap away).
/// </summary>
public partial class Main : Node3D
{
    private const int Port = 7777;
    private const int MaxPlayers = 4;

    private readonly List<Area3D> _plates = new();
    private readonly Dictionary<Area3D, StandardMaterial3D> _plateMats = new();
    private StaticBody3D _door;
    private bool _doorOpen;

    // Fairy control: _controllers[i] is the peer id driving fairy i, or 0 for a bot
    private readonly Player[] _fairies = new Player[Fairies.Count];
    private readonly long[] _controllers = new long[Fairies.Count];
    private long _localPeer; // 0 while offline
    private bool _isServer;

    private Node3D _players;
    private CameraRig _rig;
    private Control _menu;
    private Label _status;
    private LineEdit _ip;
    private OptionButton _fairyPicker;

    private FairyType ChosenFairy => (FairyType)_fairyPicker.Selected;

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

        // Testing shortcuts: godot -- --fairy=small --host  |  godot -- --fairy=heavy --join=127.0.0.1
        var args = OS.GetCmdlineUserArgs();
        foreach (var arg in args)
        {
            if (arg.StartsWith("--fairy=") &&
                System.Enum.TryParse<FairyType>(arg.Substring(8), true, out var fairy))
                _fairyPicker.Select((int)fairy);
        }
        foreach (var arg in args)
        {
            if (arg == "--auto-swap") _autoSwap = true;
        }
        foreach (var arg in args)
        {
            if (arg == "--host") Host();
            else if (arg.StartsWith("--join=")) Join(arg.Substring(7));
        }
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
    }

    private void OnPeerDisconnected(long id)
    {
        if (!_isServer) return;
        // The leaving player's fairy becomes a bot again
        for (int i = 0; i < Fairies.Count; i++)
            if (_controllers[i] == id) Rpc(nameof(SetController), i, 0L);
    }

    /// <summary>Client asks the host for its starting fairy.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestFairy(int requested) => HandleFairyRequest(Multiplayer.GetRemoteSenderId(), requested);

    /// <summary>Client asks the host to swap into a bot fairy.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestSwap(int target) => HandleSwap(Multiplayer.GetRemoteSenderId(), target);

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

    private void AskToSwap(int target)
    {
        if (_isServer) HandleSwap(1, target);
        else RpcId(1, nameof(RequestSwap), target);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetController(int fairy, long peer)
    {
        _controllers[fairy] = peer;
        _fairies[fairy].SetController(peer);
        GD.Print($"{(FairyType)fairy} -> {(peer == 0 ? "bot" : $"peer {peer}")}");
        UpdateRoles();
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

    // ---------------------------------------------------------------- fairy swapping

    private void HandleSwapInput()
    {
        if (_rig.Target == null) return;

        if (Input.IsActionJustPressed(InputSetup.Swap) && _rig.Highlighted != null)
        {
            AskToSwap((int)_rig.Highlighted.Fairy);
        }
        else if (Input.IsActionJustPressed(InputSetup.SwapCycle))
        {
            SwapToNextBot();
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

    // Testing shortcut (--auto-swap): swap once, one second after getting a fairy
    private bool _autoSwap;
    private double _autoSwapTimer;

    private void TickAutoSwap(double delta)
    {
        if (!_autoSwap || _rig.Target == null) return;
        _autoSwapTimer += delta;
        if (_autoSwapTimer < 1.0) return;
        _autoSwap = false;
        SwapToNextBot();
    }

    // ---------------------------------------------------------------- puzzle logic

    private static bool IsPressed(Area3D plate) => plate.GetOverlappingBodies().Any(b => b is Player);

    public override void _PhysicsProcess(double delta)
    {
        // Skip while offline or still connecting (unique id is not available yet)
        var peer = Multiplayer.MultiplayerPeer;
        if (peer == null || peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected) return;
        if (!_isServer) return;
        bool shouldOpen = _plates.All(IsPressed);
        if (shouldOpen != _doorOpen) Rpc(nameof(SetDoor), shouldOpen);
    }

    public override void _Process(double delta)
    {
        HandleSwapInput();
        TickAutoSwap(delta);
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

        // Two widely separated plates: players must coordinate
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

        _status.Text = "WASD / left stick: move. Mouse / right stick: camera. Space / A: jump, press again in the air and hold to fly. " +
                       "E / Y: swap to the bot fairy you aim at. Q / LB: next free fairy. Esc: free mouse.";
    }
}
