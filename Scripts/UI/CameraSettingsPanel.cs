using Godot;

namespace CoopWalk.UI;

/// <summary>Camera options: sensitivity, inverted axes and the shake and speed effects.</summary>
public partial class CameraSettingsPanel : VBoxContainer
{
    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);

        AddSlider("Mouse sensitivity", () => GameSettings.MouseSensitivity, v => GameSettings.MouseSensitivity = v);
        AddSlider("Stick sensitivity", () => GameSettings.StickSensitivity, v => GameSettings.StickSensitivity = v);
        AddToggle("Invert camera X", () => GameSettings.InvertX, on => GameSettings.InvertX = on);
        AddToggle("Invert camera Y", () => GameSettings.InvertY, on => GameSettings.InvertY = on);
        AddToggle("Camera shake and speed effect", () => GameSettings.CameraEffects, on => GameSettings.CameraEffects = on);
    }

    private void AddSlider(string label, System.Func<float> read, System.Action<float> apply) =>
        UiTheme.AddPercentSlider(this, label, 25, 300, read, v =>
        {
            apply(v);
            GameSettings.Save();
        });

    private void AddToggle(string label, System.Func<bool> read, System.Action<bool> apply) =>
        UiTheme.AddToggle(this, label, read, on =>
        {
            apply(on);
            GameSettings.Save();
        });
}
