using Godot;

namespace CoopWalk.UI;

/// <summary>General game options: the language.</summary>
public partial class GameSettingsPanel : VBoxContainer
{
    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);

        var picker = UiTheme.AddRow(this, "Language", new OptionButton
        {
            AutoTranslateMode = AutoTranslateModeEnum.Disabled, // every language is named in itself
        });
        foreach (var (_, name) in Loc.Languages) picker.AddItem(name);

        void Select() => picker.Select(Mathf.Max(System.Array.FindIndex(Loc.Languages, l => l.Locale == GameSettings.Language), 0));
        picker.VisibilityChanged += Select;
        Select();
        picker.ItemSelected += index =>
        {
            GameSettings.Language = Loc.Languages[index].Locale;
            GameSettings.Save();
            Loc.Apply();
        };
    }
}
