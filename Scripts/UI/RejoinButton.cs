using Godot;

namespace CoopWalk.UI;

/// <summary>
/// Title screen button back into the game we lost the connection to (see <see cref="LostSession"/>).
/// Hidden unless there is one.
/// </summary>
public partial class RejoinButton : Button
{
    public Game Game { get; set; }

    public override void _Ready()
    {
        ThemeTypeVariation = UiTheme.Primary;
        CustomMinimumSize = new Vector2(0, 48);
        Alignment = HorizontalAlignment.Left;
        Pressed += () => Game.Session.Rejoin();
        Refresh(); // before the menu picks the button to focus
    }

    public override void _Process(double delta) => Refresh();

    private void Refresh()
    {
        var target = LostSession.Target;
        Visible = target != null;
        if (target != null) Text = target.IsSteam ? "Rejoin Steam game" : Loc.T("Rejoin {0}", target.Address);
    }
}
