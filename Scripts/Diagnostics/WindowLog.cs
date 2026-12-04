using Godot;

namespace CoopWalk.Diagnostics;

/// <summary>
/// Logs what happens to the game window (focus, minimize, restore, close), so a report can explain
/// problems such as the window not coming back after Alt+Tab.
/// </summary>
public partial class WindowLog : Node
{
    private DisplayServer.WindowMode _mode;

    public override void _Ready()
    {
        // The window can change while the tree is paused
        ProcessMode = ProcessModeEnum.Always;
        _mode = DisplayServer.WindowGetMode();
        Log("opened");
    }

    public override void _Process(double delta)
    {
        // Godot has no notification for minimize and restore
        var mode = DisplayServer.WindowGetMode();
        if (mode == _mode) return;
        var previous = _mode;
        _mode = mode;
        Log($"mode changed from {previous}");
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusIn) Log("focus gained");
        else if (what == NotificationApplicationFocusOut) Log("focus lost");
        else if (what == NotificationWMCloseRequest) Log("close requested");
    }

    private static void Log(string what) =>
        GD.Print($"Window {what} | {Time.GetTimeStringFromSystem()} mode={DisplayServer.WindowGetMode()} " +
                 $"size={DisplayServer.WindowGetSize()} position={DisplayServer.WindowGetPosition()} mouse={Input.MouseMode}");
}
