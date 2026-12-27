using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CoopWalk.Debugging;

/// <summary>
/// Command-line shortcuts for testing (user arguments after "--"), used by tools/smoke-test.ps1:
///   --level=&lt;id&gt;        pick the level to host (forest, mandacaru, test, heavylab, smalllab, swiftlab, lanternlab)
///   --fairy=&lt;name&gt;      pick the starting fairy
///   --host / --join=&lt;ip&gt; / --split=&lt;2..4&gt;   start a session
///   --port=&lt;n&gt;          host or join on another LAN port, to test beside another running session
///   --couch=&lt;1..4&gt;      with --host or --join: how many players share this screen
///   --lobby             choose fairies in the lobby, as players do; without it a session started from here skips it
///   --auto-swap[=s]     swap to the next free fairy s seconds (default 1) after getting one
///   --press=&lt;a,b&gt;       hold input actions (e.g. magic, grab, move_forward) after one second
///   --invite-test       with --host-steam: press the F2 invite once the lobby exists
///   --host-steam        host on Steam (needs the Steam client running; not part of the smoke test)
///   --nav-test          (test course) ask the bot map for a route around the wall and log whether it detours
///   --mechanics-test    check jump timings (and other fairy mechanics) with scripted inputs
///   --heavy-test        (test course, as Heavy) act out cling, rope and throws and log the outcomes
///   --lab-test          (small, swift or lantern lab, as that fairy) act out her mechanics
///   --hub-test          (forest, hosting) collect the sprout and plant it at the Mother Tree
///   --lobby-test        (with --lobby: --split=2, --host or --join --couch=2) choosing fairies, the countdown and who joins later, with fake gamepads
///   --bridge-test       (mandacaru as Heavy, hosting) the rope bridge: over the ground, dips under weight, every fairy walks it
///   --checkpoint-test   (forest, hosting) reach a checkpoint and walk back, for a late joiner to receive
///   --camera-test       (mandacaru or forest, hosting) in closed rooms no wall comes between a fairy and the camera
///   --settings-test     (hosting) check camera inversion, volume and that settings save and load
///   --bots-test         (heavylab as Swift, or mandacaru as Lantern, hosting) bot companions: pacing, solving alone, help requests
///   --climb-test        (mandacaru, hosting) every fairy climbs the cliff stair and the colossus' thorn steps
///   --cliff-gate-test   (mandacaru as Lantern, hosting) the cliff and gate puzzles with three bots, and the shortcuts that must not exist
///   --cave-test         (mandacaru as Heavy, hosting) the painted cave, and that nobody crosses the canyon from it
///   --fruit-test        (mandacaru as Heavy, hosting) the old mandacaru's fruit, and Jaru clings only after it
///   --flower-test       (mandacaru as Swift or Heavy, hosting) bots understand a request at the golden mark or the flower
///   --jars-test         (mandacaru as Heavy, hosting) the jars on the rocks
///   --nest-test         (mandacaru as Lantern, hosting) the colossus' first puzzle with Small as a bot, and the shortcuts that must not exist
///   --solved            every door open and the bridge locked, to look at the world after its puzzles
///   --progress-test     (forest, hosting) the saved game: what comes back after loading again, and starting over
///   --root-test         (forest, hosting as Heavy) the hall under the Mother Tree: the four seeds, the way down, each fairy's part, the water
///   --progress=&lt;file&gt;   save and load the group's progress there; without it, sessions started from here do neither
///   --juice-test        (test course, hosting) every fairy's jump, landing and flight: dust, squash, sounds, camera shake
///   --pillar-test       (mandacaru or forest, hosting) no fairy can fly onto the valley's chest pillar from anywhere around it
///   --forest-walk-test  (forest, hosting) a fairy put along Level 1's trail inside the forest stays there
///   --ui-tour=<dir>     (windowed) screenshots of every page of the main menu, or with --host of the HUD and pause menu
///   --forest-tour=<dir> (forest, hosting, windowed) screenshots of the hub and Level 1 at its main places, for looking at the world
///   --jump-reel         (test course, hosting, windowed; with --write-movie) every fairy taps, jumps and flies by a ruler
///   --fix-test          (test course, hosting) bots at a precipice, dropping a stone inside a fairy, voice after rejoin
///   --menu-pointer-test (main menu) mouse and keyboard take turns, and only one line is ever marked
///   --device-test       (--split=4) check device assignment, joining, unplugging and plugging back with fake gamepads
///   --couch-test        (test course, --host or --join with --couch=2) friends joining and leaving a shared screen online, with fake gamepads
///   --quit-with-client  (hosting) quit like the menu does, four seconds after a client connects
///   --rejoin-test       (joining) once disconnected, press Rejoin
///   --voice-tone        send a 440 Hz tone as voice instead of the microphone
///   --log-positions     the host prints every fairy's position every two seconds
///   --fake-build=<x>    pretend to be release build x (tests the version check when joining)
///   --report            send a problem report two seconds after start (saved locally without an upload address)
///   --report-form       open the report form once a level is loaded (with --photo: check its look)
///   --photo=&lt;file.png&gt;  windowed only: photograph the fairies (or the split-screen, or the main menu
///                       when no session starts), save, quit
///   --view=x,y,z,tx,ty,tz  with --photo: place the photo camera and point it
///   --photo-at=&lt;s&gt;     with --photo: take it s seconds after start instead of 5 (e.g. to catch bots at work)
///   --bloom             show the level restored
///   --pause             open the pause menu once the level is loaded (with --photo: check its look)
/// </summary>
public partial class DebugShortcuts : Node
{
    public Game Game { get; set; }

    /// <summary>The scripted in-game tests, by command-line flag. A new test is one line here.</summary>
    private static readonly Dictionary<string, Func<TestScenario>> Scenarios = new()
    {
        ["--heavy-test"] = () => new HeavyTest(),
        ["--lab-test"] = () => new FairyLabTest(),
        ["--hub-test"] = () => new HubTest(),
        ["--lobby-test"] = () => new LobbyTest(),
        ["--bots-test"] = () => new BotCompanionTest(),
        ["--mandacaru-test"] = () => new MandacaruTest(),
        ["--gourd-test"] = () => new GourdTest(),
        ["--bridge-test"] = () => new BridgeTest(),
        ["--checkpoint-test"] = () => new CheckpointTest(),
        ["--settings-test"] = () => new SettingsTest(),
        ["--camera-test"] = () => new CameraTest(),
        ["--fix-test"] = () => new RegressionTest(),
        ["--couch-test"] = () => new CouchTest(),
        ["--menu-pointer-test"] = () => new MenuPointerTest(),
        ["--device-test"] = () => new DeviceTest(),
        ["--rejoin-test"] = () => new RejoinTest(),
        ["--climb-test"] = () => new ClimbTest(),
        ["--jump-reel"] = () => new JumpReel(),
        ["--juice-test"] = () => new JuiceTest(),
        ["--forest-walk-test"] = () => new ForestWalkTest(),
        ["--pillar-test"] = () => new PillarTest(),
        ["--nest-test"] = () => new NestTest(),
        ["--cave-test"] = () => new DetourTest(),
        ["--fruit-test"] = () => new FruitTest(),
        ["--flower-test"] = () => new FlowerBotsTest(),
        ["--fallen-test"] = () => new FallenTest(),
        ["--progress-test"] = () => new ProgressTest(),
        ["--root-test"] = () => new RootTest(),
        ["--return-test"] = () => new ReturnTest(),
        ["--jars-test"] = () => new DetourTest { Jars = true },
        ["--cliff-gate-test"] = () => new CliffGateTest(),
    };

    private bool _autoSwap;
    private double _autoSwapDelay = 1.0;
    private string _autoPress;
    private double _autoTimer;
    private bool _logPositions;
    private double _logTimer;
    private bool _navTest;
    private bool _navDoorOpened;
    private bool _inviteTest;
    private bool _sendReport;
    private double _reportTimer;
    private double _reportFormTimer;
    private string _photoPath;
    private double _photoTimer;
    private double _photoAt = 5.0; // --photo-at: seconds after start
    private Camera3D _photoCamera;
    private bool _openPause;
    private bool _openReportForm;
    private float[] _view;   // --view: photo camera position and target
    private bool _bloom;
    private bool _solved;    // --solved: every door open and bridge locked, as if the puzzles were done
    private bool _quitWithClient;
    private double _quitTimer;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; // photos and timers also while the game is paused
        var args = OS.GetCmdlineUserArgs();
        // A test must neither start from the player's saved game nor write over it
        if (args.Any(a => a is "--host" or "--host-steam" || a.StartsWith("--split="))) Progress.Path = "";
        // Tests start with a fairy in hand, unless the lobby is what they are about
        Game.Lobby.Skip = args.Any(a => a is "--host" or "--host-steam" || a.StartsWith("--split=") || a.StartsWith("--join=")) && !args.Contains("--lobby");
        // Options first, then the session start, so the options apply to it
        foreach (var arg in args)
        {
            if (arg.StartsWith("--fairy=") && Enum.TryParse<FairyType>(arg[8..], true, out var fairy))
                Game.Menu.SelectFairy(fairy);
            else if (arg.StartsWith("--port=")) SessionManager.Port = int.Parse(arg[7..]);
            else if (arg.StartsWith("--couch=")) Game.Menu.SetOnlinePlayers(int.Parse(arg[8..]));
            else if (arg.StartsWith("--level=")) Game.Menu.SelectLevel(arg[8..]);
            else if (arg.StartsWith("--progress=")) Progress.Path = arg[11..];
            else if (arg == "--auto-swap") _autoSwap = true;
            else if (arg.StartsWith("--auto-swap=") &&
                     double.TryParse(arg[12..], NumberStyles.Float, CultureInfo.InvariantCulture, out var delay))
            {
                _autoSwap = true;
                _autoSwapDelay = delay;
            }
            else if (arg.StartsWith("--press=")) _autoPress = arg[8..];
            else if (arg == "--log-positions") _logPositions = true;
            else if (arg.StartsWith("--photo=")) _photoPath = arg[8..];
            else if (arg.StartsWith("--photo-at=")) _photoAt = double.Parse(arg[11..], CultureInfo.InvariantCulture);
            else if (arg.StartsWith("--fake-build=")) BuildInfo.Override(arg[13..]);
            else if (arg == "--nav-test") _navTest = true;
            else if (arg == "--mechanics-test") { MechanicsTest.Run(); MovementTable.Run(); }
            else if (arg == "--invite-test") _inviteTest = true;
            else if (arg == "--report") _sendReport = true;
            else if (arg == "--pause") _openPause = true;
            else if (arg == "--report-form") _openReportForm = true;
            else if (arg == "--bloom") _bloom = true;
            else if (arg == "--solved") _solved = true;
            else if (arg == "--quit-with-client") _quitWithClient = true;
            else if (arg.StartsWith("--view="))
                _view = arg[7..].Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            else if (arg == "--voice-tone") Game.Voice.TestTone = true;
            else if (arg.StartsWith("--forest-tour="))
                AddChild(new ForestTour(arg[14..]) { Game = Game });
            else if (arg.StartsWith("--ui-tour="))
                AddChild(new UiTour(arg[10..]) { Game = Game });
            else if (Scenarios.TryGetValue(arg, out var create))
            {
                var scenario = create();
                scenario.Game = Game;
                AddChild(scenario);
            }
        }
        foreach (var arg in args)
        {
            if (arg == "--host") Game.Session.HostLan();
            else if (arg == "--host-steam") Game.Session.HostSteam();
            // Not again after a lost connection reloaded the scene: the player decides about rejoining
            else if (arg.StartsWith("--join=") && LostSession.Target == null) Game.Session.JoinLan(arg[7..]);
            else if (arg.StartsWith("--split=") && int.TryParse(arg[8..], out int players)) Game.Session.StartSplitScreen(players);
        }
    }

    public override void _Process(double delta)
    {
        TickAutoInput(delta);
        TickPositionLog(delta);
        TickPhoto(delta);
        TickNavTest();
        if (_quitWithClient && Game.IsActiveHost && Multiplayer.GetPeers().Length > 0 && (_quitTimer += delta) > 4.0)
        {
            _quitWithClient = false;
            GD.Print("Test: host quitting");
            Game.Session.QuitGame();
        }
        if (_bloom && Game.Levels.Current != null)
        {
            _bloom = false;
            Game.Levels.Current.Restore();
        }
        if (_solved && Game.Levels.Current is { } level)
        {
            _solved = false;
            foreach (var node in level.FindChildren("*", "", true, false))
                if (node is Door door) door.Latched = true;
                else if (node is SwingBridge bridge) bridge.Kept = 1; // laid across at once
        }
        if (_inviteTest && SteamService.InLobby)
        {
            _inviteTest = false;
            Game.Session.InviteFriends();
        }
        if (_openPause && Game.Levels.Current != null && !Game.Pause.IsOpen)
        {
            _openPause = false;
            Game.Pause.Open();
            GD.Print("Test: pause menu opened");
        }
        if (_sendReport && (_reportTimer += delta) > 2.0)
        {
            _sendReport = false;
            Game.Reports.SendReport("Test report");
        }
        // After the photo camera is placed, so the form's screenshot shows the same view. The form does not open
        // while a report is being sent (--report, slow on a cold CI machine), so it waits for that
        if (_openReportForm && Game.Levels.Current != null && (_reportFormTimer += delta) > 2.5 && !Game.Reports.IsBusy)
        {
            _openReportForm = false;
            Game.ReportForm.Open();
        }
    }

    private void TickAutoInput(double delta)
    {
        var slot = Game.Locals.Slots[0];
        if (slot.Rig.Target == null || (!_autoSwap && _autoPress == null)) return;
        _autoTimer += delta;
        if (_autoTimer < 1.0) return;
        if (_autoSwap && _autoTimer >= _autoSwapDelay)
        {
            _autoSwap = false;
            Game.Roster.SwapToNextBot(slot);
        }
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

    /// <summary>Waits for the bot map, then asks for a route from one side of the test wall to the other.</summary>
    private void TickNavTest()
    {
        if (!_navTest || Game.Navigation.Polygons == 0) return;
        var from = new Vector3(-10, 0.3f, 6);
        var to = new Vector3(-10, 0.3f, -18); // behind the left wall piece, whose gap is at the centre
        var path = Game.Navigation.FindPath(from, to);
        if (path.Length == 0) return; // the map is not synced yet: try again next frame
        // The door is the only way through the wall: no route while it is closed, one after it opens
        if (!_navDoorOpened)
        {
            bool blocked = path[^1].DistanceTo(to) > 3f;
            GD.Print($"Nav test: closed door {(blocked ? "blocks the route" : "FAILED to block the route")}");
            Game.Levels.Current.GetNode<Door>("Door").Latched = true;
            _navDoorOpened = true;
            return;
        }
        if (path[^1].DistanceTo(to) > 3f) return; // still baking the open door
        _navTest = false;
        float length = 0;
        for (int i = 1; i < path.Length; i++) length += path[i - 1].DistanceTo(path[i]);
        float straight = from.DistanceTo(to);
        GD.Print($"Nav test: route {length:0.0} m for a straight {straight:0.0} m -> " + (length > straight * 1.15f ? "detours around the wall" : "goes straight"));
    }

    private void TickPositionLog(double delta)
    {
        if (!_logPositions || !Game.IsServer) return;
        _logTimer += delta;
        if (_logTimer < 2.0) return;
        _logTimer = 0;
        GD.Print("Positions: " + string.Join("  ", Game.Roster.All.Select(f =>
            $"{f.Stats.DisplayName}({f.GlobalPosition.X:0.0}, {f.GlobalPosition.Z:0.0}, up {f.GlobalPosition.Y:0.0})")));
    }

    private void TickPhoto(double delta)
    {
        var level = Game.Levels.Current;
        if (_photoPath == null) return;
        _photoTimer += delta;
        // In split-screen the photo is just the whole screen (all views); with no level, the menu
        if (_photoCamera == null && _photoTimer > 1.5 && level != null && !Game.Locals.IsSplit && !Game.Pause.IsOpen)
        {
            var spawn = level.SpawnPoint;
            _photoCamera = new Camera3D { Current = true, Fov = 40 };
            AddChild(_photoCamera);
            _photoCamera.GlobalPosition = spawn + new Vector3(0, 1.6f, -6.5f);
            _photoCamera.LookAt(spawn + new Vector3(0, 1.0f, 0), Vector3.Up);
            if (_view is { Length: 6 })
            {
                _photoCamera.Fov = 70;
                _photoCamera.GlobalPosition = new Vector3(_view[0], _view[1], _view[2]);
                _photoCamera.LookAt(new Vector3(_view[3], _view[4], _view[5]), Vector3.Up);
            }
            foreach (var fairy in Game.Roster.All) fairy.Rotation = Vector3.Zero; // face the camera (-Z)
        }
        if (_photoTimer > _photoAt) // 5 s by default: long enough for --bloom to finish
        {
            var err = GetViewport().GetTexture().GetImage().SavePng(_photoPath);
            GD.Print(err == Error.Ok ? $"Photo saved to {_photoPath}" : $"Photo failed: {err}");
            _photoPath = null;
            GetTree().Quit();
        }
    }
}
