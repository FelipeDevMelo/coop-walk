using Godot;

namespace CoopWalk.UI;

/// <summary>Camera and sound options, shown in the main menu and the pause menu.</summary>
public partial class SettingsPanel : VBoxContainer
{
    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);

        AddSlider("Mouse sensitivity", 25, 300, () => GameSettings.MouseSensitivity, v => GameSettings.MouseSensitivity = v);
        AddSlider("Stick sensitivity", 25, 300, () => GameSettings.StickSensitivity, v => GameSettings.StickSensitivity = v);
        AddToggle("Invert camera X", () => GameSettings.InvertX, on => GameSettings.InvertX = on);
        AddToggle("Invert camera Y", () => GameSettings.InvertY, on => GameSettings.InvertY = on);
        AddSlider("Game volume", 0, 100, () => GameSettings.Volume, v =>
        {
            GameSettings.Volume = v;
            GameSettings.ApplyVolume();
        });
    }

    private void AddSlider(string label, int min, int max, System.Func<float> read, System.Action<float> apply) =>
        UiTheme.AddPercentSlider(this, label, min, max, read, v =>
        {
            apply(v);
            GameSettings.Save();
        });

    private void AddToggle(string label, System.Func<bool> read, System.Action<bool> apply)
    {
        var toggle = UiTheme.AddRow(this, label, new CheckButton
        {
            ButtonPressed = read(), SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        });
        toggle.VisibilityChanged += () => toggle.SetPressedNoSignal(read());
        toggle.Toggled += on =>
        {
            apply(on);
            GameSettings.Save();
        };
    }
}
