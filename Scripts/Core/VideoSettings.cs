using Godot;

namespace CoopWalk.Core;

public enum ScreenMode { Windowed, Borderless, Exclusive }

public enum ShadowQuality { Off, Low, High }

/// <summary>
/// The player's graphics choices, saved in user://video.cfg. This class only holds and stores them;
/// <see cref="VideoOptions"/> puts them into effect. The defaults match the game without a file.
/// </summary>
public static class VideoSettings
{
    private const string Section = "video";

    /// <summary>Where the choices are saved; tests point it elsewhere so they never touch the player's.</summary>
    public static string Path { get; set; } = "user://video.cfg";

    public static ScreenMode Mode { get; set; } = ScreenMode.Windowed;

    /// <summary>Window size in windowed mode; zero leaves the window as it opened.</summary>
    public static Vector2I WindowSize { get; set; }

    public static bool VSync { get; set; } = true;

    /// <summary>Frames per second cap, 0 for none.</summary>
    public static int MaxFps { get; set; }

    public static ShadowQuality Shadows { get; set; } = ShadowQuality.High;

    public static Viewport.Msaa Msaa { get; set; } = Viewport.Msaa.Disabled;

    /// <summary>3D resolution relative to the window, 0.5..1.</summary>
    public static float RenderScale { get; set; } = 1f;

    public static void Load()
    {
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok) return;
        Mode = (ScreenMode)file.GetValue(Section, "mode", (int)Mode).AsInt32();
        WindowSize = file.GetValue(Section, "window_size", WindowSize).AsVector2I();
        VSync = file.GetValue(Section, "vsync", VSync).AsBool();
        MaxFps = file.GetValue(Section, "max_fps", MaxFps).AsInt32();
        Shadows = (ShadowQuality)file.GetValue(Section, "shadows", (int)Shadows).AsInt32();
        Msaa = (Viewport.Msaa)file.GetValue(Section, "msaa", (int)Msaa).AsInt32();
        RenderScale = file.GetValue(Section, "render_scale", RenderScale).AsSingle();
    }

    public static void Save()
    {
        var file = new ConfigFile();
        file.SetValue(Section, "mode", (int)Mode);
        file.SetValue(Section, "window_size", WindowSize);
        file.SetValue(Section, "vsync", VSync);
        file.SetValue(Section, "max_fps", MaxFps);
        file.SetValue(Section, "shadows", (int)Shadows);
        file.SetValue(Section, "msaa", (int)Msaa);
        file.SetValue(Section, "render_scale", RenderScale);
        var error = file.Save(Path);
        if (error != Error.Ok) GD.Print($"Could not save video settings: {error}");
    }
}
