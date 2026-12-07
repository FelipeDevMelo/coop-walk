using Godot;

namespace CoopWalk.Core;

/// <summary>
/// Puts <see cref="VideoSettings"/> into effect: window, frame pacing, anti-aliasing, render scale
/// and shadows. Levels and split-screen views appear later, so it also dresses new nodes.
/// </summary>
public partial class VideoOptions : Node
{
    // The cap the game was launched with (--max-fps), which "Unlimited" must not erase. Static:
    // read once, because the node is created again each time the scene reloads.
    private static readonly int LaunchFps = Engine.MaxFps;

    public override void _Ready()
    {
        GetTree().NodeAdded += Dress;
        Apply();
    }

    public override void _ExitTree() => GetTree().NodeAdded -= Dress;

    public void Apply()
    {
        ApplyWindow();
        DisplayServer.WindowSetVsyncMode(VideoSettings.VSync
            ? DisplayServer.VSyncMode.Enabled
            : DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = VideoSettings.MaxFps > 0 ? VideoSettings.MaxFps : LaunchFps;
        RenderingServer.DirectionalShadowAtlasSetSize(VideoSettings.Shadows == ShadowQuality.Low ? 2048 : 4096, true);
        DressTree(GetTree().Root);
    }

    private void DressTree(Node node)
    {
        Dress(node);
        foreach (var child in node.GetChildren()) DressTree(child);
    }

    private static void Dress(Node node)
    {
        if (node is Viewport viewport)
        {
            viewport.Msaa3D = VideoSettings.Msaa;
            viewport.Scaling3DScale = VideoSettings.RenderScale;
        }
        else if (node is DirectionalLight3D sun)
        {
            // Every sun in the game casts shadows by design, so the choice alone decides
            sun.ShadowEnabled = VideoSettings.Shadows != ShadowQuality.Off;
        }
    }

    /// <summary>Touches the window only when a choice differs, so a maximized window stays maximized.</summary>
    private static void ApplyWindow()
    {
        var wanted = VideoSettings.Mode switch
        {
            ScreenMode.Borderless => DisplayServer.WindowMode.Fullscreen,
            ScreenMode.Exclusive => DisplayServer.WindowMode.ExclusiveFullscreen,
            _ => DisplayServer.WindowMode.Windowed,
        };
        var current = DisplayServer.WindowGetMode();
        bool isFullscreen = current is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        if (current != wanted && (isFullscreen || wanted != DisplayServer.WindowMode.Windowed))
            DisplayServer.WindowSetMode(wanted);

        var size = VideoSettings.WindowSize;
        if (VideoSettings.Mode != ScreenMode.Windowed || size == Vector2I.Zero || DisplayServer.WindowGetSize() == size) return;
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(size);
        var screen = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
        DisplayServer.WindowSetPosition(screen.Position + (screen.Size - size).Clamp(Vector2I.Zero, screen.Size) / 2);
    }
}
