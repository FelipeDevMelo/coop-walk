using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.UI;

/// <summary>Graphics options: screen, frame rate and image quality.</summary>
public partial class VideoSettingsPanel : VBoxContainer
{
    private static readonly Vector2I[] Sizes =
    {
        new(1152, 648), new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3840, 2160),
    };

    public VideoOptions Video { get; set; }

    private readonly List<System.Action> _refresh = new();

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);

        AddPicker("Screen", new[] { "Windowed", "Borderless fullscreen", "Exclusive fullscreen" },
            () => (int)VideoSettings.Mode, i => VideoSettings.Mode = (ScreenMode)i);

        var screen = DisplayServer.ScreenGetSize();
        var sizes = Sizes.Where(s => screen == Vector2I.Zero || (s.X <= screen.X && s.Y <= screen.Y)).ToList();
        sizes.Insert(0, Vector2I.Zero);
        var size = AddPicker("Window size", sizes.Select(s => s == Vector2I.Zero ? "Default" : $"{s.X} x {s.Y}").ToArray(),
            () => Mathf.Max(sizes.IndexOf(VideoSettings.WindowSize), 0), i => VideoSettings.WindowSize = sizes[i]);
        _refresh.Add(() => size.Disabled = VideoSettings.Mode != ScreenMode.Windowed);

        UiTheme.AddToggle(this, "VSync", () => VideoSettings.VSync, on =>
        {
            VideoSettings.VSync = on;
            Changed();
        });

        int[] caps = { 0, 30, 60, 120, 144, 240 };
        AddPicker("FPS limit", caps.Select(c => c == 0 ? "Unlimited" : $"{c} FPS").ToArray(),
            () => Mathf.Max(System.Array.IndexOf(caps, VideoSettings.MaxFps), 0), i => VideoSettings.MaxFps = caps[i]);

        AddPicker("Shadows", new[] { "Off", "Low", "High" },
            () => (int)VideoSettings.Shadows, i => VideoSettings.Shadows = (ShadowQuality)i);

        AddPicker("Anti-aliasing", new[] { "Off", "MSAA 2x", "MSAA 4x", "MSAA 8x" },
            () => (int)VideoSettings.Msaa, i => VideoSettings.Msaa = (Viewport.Msaa)i);

        UiTheme.AddPercentSlider(this, "Render scale", 50, 100, () => VideoSettings.RenderScale, v =>
        {
            VideoSettings.RenderScale = v;
            Changed();
        });
        UiTheme.AddLabel(this, "Lower the render scale or shadows if the game runs slowly.", UiTheme.Hint);

        // Another menu's copy of this page may have changed the values
        VisibilityChanged += Refresh;
        Refresh();
    }

    private OptionButton AddPicker(string label, string[] items, System.Func<int> read, System.Action<int> apply)
    {
        var picker = UiTheme.AddRow(this, label, new OptionButton());
        foreach (var item in items) picker.AddItem(item);
        _refresh.Add(() => picker.Select(read()));
        picker.ItemSelected += index =>
        {
            apply((int)index);
            Changed();
        };
        return picker;
    }

    private void Changed()
    {
        VideoSettings.Save();
        Video.Apply();
        Refresh();
    }

    private void Refresh()
    {
        foreach (var refresh in _refresh) refresh();
    }
}
