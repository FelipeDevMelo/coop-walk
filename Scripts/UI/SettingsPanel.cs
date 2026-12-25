using Godot;
using System.Collections.Generic;

namespace CoopWalk.UI;

/// <summary>
/// The settings page of the main menu and the pause menu: a row of tabs (video, audio, camera, controls, game) over
/// one panel each. Tabs are plain buttons, so they work with mouse, keyboard and gamepad.
/// </summary>
public partial class SettingsPanel : VBoxContainer
{
    public Game Game { get; set; }

    /// <summary>When set, the tab contents scroll inside this height (for menus that do not scroll).</summary>
    public float ScrollHeight { get; set; }

    private readonly List<(Button Tab, Control Panel)> _tabs = new();
    private HBoxContainer _bar;
    private Container _content;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 12);

        _bar = new HBoxContainer();
        _bar.AddThemeConstantOverride("separation", 8);
        AddChild(_bar);

        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        if (ScrollHeight > 0)
        {
            var scroll = new ScrollContainer
            {
                CustomMinimumSize = new Vector2(0, ScrollHeight),
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                FollowFocus = true,
            };
            // Keeps the values clear of the scroll bar
            var gutter = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            gutter.AddThemeConstantOverride("margin_right", 20);
            gutter.AddChild(_content);
            scroll.AddChild(gutter);
            AddChild(scroll);
        }
        else AddChild(_content);

        AddTab("Video", new VideoSettingsPanel { Video = Game.Video });
        AddTab("Audio", BuildAudio());
        AddTab("Camera", new CameraSettingsPanel());
        AddTab("Controls", new ControlsSettingsPanel());
        AddTab("Game", new GameSettingsPanel());
        Show(0);
    }

    private Control BuildAudio()
    {
        var panel = new VBoxContainer();
        panel.AddThemeConstantOverride("separation", 8);
        UiRows.AddPercentSlider(panel, "Game volume", 0, 100, () => GameSettings.Volume, v =>
        {
            GameSettings.Volume = v;
            GameSettings.ApplyVolume();
            GameSettings.Save();
        });
        panel.AddChild(new HSeparator());
        panel.AddChild(new VoiceSettingsPanel { Voice = Game.Voice });
        return panel;
    }

    private void AddTab(string name, Control panel)
    {
        int index = _tabs.Count;
        var tab = UiTheme.AddButton(_bar, name, () => Show(index), "");
        tab.CustomMinimumSize = Vector2.Zero;
        tab.Alignment = HorizontalAlignment.Center;
        tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _content.AddChild(panel);
        _tabs.Add((tab, panel));
    }

    private void Show(int index)
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            // Red marks the open tab; ink only says where the focus is
            _tabs[i].Tab.ThemeTypeVariation = i == index ? UiTheme.OpenTab : "";
            _tabs[i].Panel.Visible = i == index;
        }
    }
}
