using Godot;
using System.Linq;

namespace CoopWalk.UI;

/// <summary>
/// The pause menu's page with the players at this machine: who is here, how one more joins (a press on
/// their device, heard by <see cref="CouchPlayers"/> while the page shows) and a button for each friend to leave.
/// </summary>
public partial class CouchPage : VBoxContainer
{
    public Game Game { get; set; }

    /// <summary>A friend's Leave button was pressed; the menu asks before doing it.</summary>
    public System.Action<int> LeaveAsked { get; set; }

    private readonly Label[] _players = new Label[Game.MaxPlayers];
    private readonly Button[] _leave = new Button[Game.MaxPlayers];
    private Label _how;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        for (int i = 0; i < Game.MaxPlayers; i++)
        {
            int seat = i;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            AddChild(row);
            _players[i] = UiTheme.AddLabel(row, "");
            _players[i].SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (i == 0) continue; // the first player leaves by leaving the game
            _leave[i] = new Button { Text = "Leave" };
            _leave[i].Pressed += () => LeaveAsked?.Invoke(seat);
            row.AddChild(_leave[i]);
        }
        _how = UiTheme.AddLabel(this, "", UiTheme.Hint);
        _how.CustomMinimumSize = new Vector2(440, 0);
        VisibilityChanged += () => Game.Couch.Adding = IsVisibleInTree();
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree()) Refresh();
    }

    private void Refresh()
    {
        var slots = Game.Locals.Slots;
        for (int i = 0; i < Game.MaxPlayers; i++)
        {
            var slot = slots.FirstOrDefault(s => s.Seat == i);
            _players[i].GetParent<Control>().Visible = slot != null;
            if (slot == null) continue;
            _players[i].Text = $"{Loc.T("Player {0}", i + 1)}: {(slots.Count > 1 ? slot.Device : Game.Couch.FirstDevice).Name}";
        }
        bool keyboardFree = slots.Count > 1 ? slots.All(s => !s.Device.IsKeyboard) : !Game.Couch.FirstDevice.IsKeyboard;
        _how.Text = Game.Locals.Hotplug.AnyoneWaiting ? "A player has no device yet. Go back to the game and press a button on an unused gamepad."
            : !Game.Couch.HasRoom ? "The game is full: every fairy has a player."
            : keyboardFree ? "To add a player, press Start on another gamepad, or Enter on the keyboard."
            : "To add a player, press Start on the gamepad they will use.";
    }
}
