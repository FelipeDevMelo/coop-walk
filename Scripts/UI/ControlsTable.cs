using Godot;

namespace CoopWalk.UI;

/// <summary>The controls reference shown in the main menu and the pause menu.</summary>
public static class ControlsTable
{
    private static readonly string[,] Rows =
    {
        { "Move", "W A S D", "Left stick" },
        { "Camera", "Mouse", "Right stick" },
        { "Jump, again in the air to fly (hold)", "Space", "A" },
        { "Flower magic (hold)", "Left mouse", "RT" },
        { "Grab and carry (hold)", "F", "X" },
        { "Heavy: cling to walls, hang on ropes (hold)", "Left mouse", "RT" },
        { "Heavy: charge a throw, release to throw", "Right mouse", "RB" },
        { "Small: ride / leave an animal", "Left mouse", "RT" },
        { "Swift: dash in the air", "Right mouse", "RB" },
        { "Swap to the fairy you aim at", "E", "Y" },
        { "Swap to the next free fairy", "Q", "LB" },
        { "Aimed bot: follow or wait", "C", "B" },
        { "All bots follow / wait", "Z / V", "D-pad up / down" },
        { "Talk (hold) / open mic (see Settings, Audio)", "T / M", "L3 / D-pad left" },
        { "Invite Steam friends", "F2", "Back" },
        { "Pause", "Esc", "Start" },
        { "Send a problem report", "F9", "" },
    };

    public static GridContainer Build()
    {
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 32);
        grid.AddThemeConstantOverride("v_separation", 6);
        foreach (var head in new[] { "Action", "Keyboard + mouse", "Gamepad" })
            grid.AddChild(new Label { Text = head, ThemeTypeVariation = UiTheme.Hint });
        for (int r = 0; r < Rows.GetLength(0); r++)
            for (int c = 0; c < 3; c++)
            {
                var cell = new Label { Text = Rows[r, c] };
                cell.AddThemeFontSizeOverride("font_size", 18);
                if (c > 0) cell.AddThemeColorOverride("font_color", UiTheme.GoldLight);
                grid.AddChild(cell);
            }
        return grid;
    }
}
