using Godot;

namespace CoopWalk.UI;

/// <summary>Continue the saved game or start over: shown before a session only when there is one for the chosen level.</summary>
public partial class ProgressPicker : VBoxContainer
{
    public Game Game { get; set; }
    /// <summary>The level chosen in the menu.</summary>
    public System.Func<string> LevelId { get; set; }

    private OptionButton _choice;
    private Label _warning;

    public override void _Ready()
    {
        _choice = UiTheme.AddRow(this, "Saved game", new OptionButton());
        _choice.AddItem("Continue where the group stopped");
        _choice.AddItem("Start over");
        _choice.ItemSelected += index =>
        {
            Game.Progress.StartOver = index == 1;
            Refresh();
        };
        _warning = UiTheme.AddLabel(this, "The saved game is replaced as soon as there is new progress.", UiTheme.Hint);
        Refresh();
    }

    /// <summary>The level or the page changed, or another page's copy was used.</summary>
    public void Refresh()
    {
        if (_choice == null) return;
        Visible = LevelId() == LevelCatalog.All[0].Id && Progress.Exists;
        _choice.Select(Game.Progress.StartOver ? 1 : 0);
        _warning.Visible = Game.Progress.StartOver;
    }
}
