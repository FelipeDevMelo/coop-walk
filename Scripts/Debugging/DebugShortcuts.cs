using Godot;
using System.Globalization;
using System.Linq;

namespace CoopWalk.Debugging;

/// <summary>
/// Command-line shortcuts for testing (user arguments after "--"), used by tools/smoke-test.ps1:
///   --level=&lt;id&gt;        pick the level to host (caatinga, test)
///   --fairy=&lt;name&gt;      pick the starting fairy
///   --host / --join=&lt;ip&gt; / --split=&lt;2..4&gt;   start a session
///   --auto-swap[=s]     swap to the next free fairy s seconds (default 1) after getting one
///   --press=&lt;a,b&gt;       hold input actions (e.g. magic, grab, move_forward) after one second
///   --voice-tone        send a 440 Hz tone as voice instead of the microphone
///   --log-positions     the host prints every fairy's position every two seconds
///   --fake-build=<x>    pretend to be release build x (tests the version check when joining)
///   --report            send a problem report two seconds after start (saved locally without an upload address)
///   --photo=&lt;file.png&gt;  windowed only: photograph the fairies (or the split-screen, or the main menu
///                       when no session starts), save, quit
///   --pause             open the pause menu once the level is loaded (with --photo: check its look)
/// </summary>
public partial class DebugShortcuts : Node
{
    public Game Game { get; set; }

    private bool _autoSwap;
    private double _autoSwapDelay = 1.0;
    private string _autoPress;
    private double _autoTimer;
    private bool _logPositions;
    private double _logTimer;
    private bool _sendReport;
    private double _reportTimer;
    private string _photoPath;
    private double _photoTimer;
    private Camera3D _photoCamera;
    private bool _openPause;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; // photos and timers also while the game is paused
        var args = OS.GetCmdlineUserArgs();
        // Options first, then the session start, so the options apply to it
        foreach (var arg in args)
        {
            if (arg.StartsWith("--fairy=") && System.Enum.TryParse<FairyType>(arg[8..], true, out var fairy))
                Game.Menu.SelectFairy(fairy);
            else if (arg.StartsWith("--level=")) Game.Menu.SelectLevel(arg[8..]);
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
            else if (arg.StartsWith("--fake-build=")) BuildInfo.Override(arg[13..]);
            else if (arg == "--report") _sendReport = true;
            else if (arg == "--pause") _openPause = true;
            else if (arg == "--voice-tone") Game.Voice.TestTone = true;
        }
        foreach (var arg in args)
        {
            if (arg == "--host") Game.Session.HostLan();
            else if (arg.StartsWith("--join=")) Game.Session.JoinLan(arg[7..]);
            else if (arg.StartsWith("--split=") && int.TryParse(arg[8..], out int players)) Game.Session.StartSplitScreen(players);
        }
    }

    public override void _Process(double delta)
    {
        TickAutoInput(delta);
        TickPositionLog(delta);
        TickPhoto(delta);
        if (_openPause && Game.Levels.Current != null && !Game.Pause.IsOpen)
        {
            _openPause = false;
            Game.Pause.Open();
            GD.Print("Test: pause menu opened");
        }
        if (_sendReport && (_reportTimer += delta) > 2.0)
        {
            _sendReport = false;
            Game.Reports.SendReport();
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

    private void TickPositionLog(double delta)
    {
        if (!_logPositions || !Game.IsServer) return;
        _logTimer += delta;
        if (_logTimer < 2.0) return;
        _logTimer = 0;
        GD.Print("Positions: " + string.Join("  ", Game.Roster.All.Select(f =>
            $"{f.Stats.DisplayName}({f.GlobalPosition.X:0.0}, {f.GlobalPosition.Z:0.0})")));
    }

    private void TickPhoto(double delta)
    {
        var level = Game.Levels.Current;
        if (_photoPath == null) return;
        _photoTimer += delta;
        // In split-screen the photo is just the whole screen (all views); with no level, the menu
        if (_photoCamera == null && _photoTimer > 1.5 && level != null && !Game.SplitScreen && !Game.Pause.IsOpen)
        {
            var spawn = level.SpawnPoint;
            _photoCamera = new Camera3D { Current = true, Fov = 40 };
            AddChild(_photoCamera);
            _photoCamera.GlobalPosition = spawn + new Vector3(0, 1.6f, -6.5f);
            _photoCamera.LookAt(spawn + new Vector3(0, 1.0f, 0), Vector3.Up);
            foreach (var fairy in Game.Roster.All) fairy.Rotation = Vector3.Zero; // face the camera (-Z)
        }
        if (_photoTimer > 2.5)
        {
            var err = GetViewport().GetTexture().GetImage().SavePng(_photoPath);
            GD.Print(err == Error.Ok ? $"Photo saved to {_photoPath}" : $"Photo failed: {err}");
            _photoPath = null;
            GetTree().Quit();
        }
    }
}
