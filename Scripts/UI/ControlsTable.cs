using Godot;
using System;

namespace CoopWalk.UI;

/// <summary>The controls reference shown in the main menu and the pause menu, with the current bindings.</summary>
public static class ControlsTable
{
    private static readonly (string Label, Func<string> Keyboard, Func<string> Gamepad)[] Rows =
    {
        ("Move", () => Keys(InputSetup.MoveForward, InputSetup.MoveLeft, InputSetup.MoveBack, InputSetup.MoveRight), () => "Left stick"),
        ("Camera", () => "Mouse", () => "Right stick"),
        Bound("Jump, again in the air to fly (hold)", InputSetup.Jump),
        Bound("Flower magic (hold)", InputSetup.Magic),
        Bound("Grab and carry (hold)", InputSetup.Grab),
        Bound("Heavy: cling to walls, hang on ropes (hold)", InputSetup.Magic),
        Bound("Heavy: charge a throw, release to throw", InputSetup.Throw),
        Bound("Small: ride / leave an animal", InputSetup.Magic),
        Bound("Swift: dash in the air", InputSetup.Throw),
        Bound("Swap to the fairy you aim at", InputSetup.Swap),
        Bound("Swap to the next free fairy", InputSetup.SwapCycle),
        Bound("Aimed bot: follow or wait", InputSetup.BotToggle),
        Bound("All bots follow", InputSetup.BotsFollowAll),
        Bound("All bots wait", InputSetup.BotsWaitAll),
        Bound("Ask for help (aim at a bot or at something)", InputSetup.Help),
        Bound("Talk (hold)", InputSetup.PushToTalk),
        Bound("Open mic on / off (see Settings, Audio)", InputSetup.ToggleOpenMic),
        ("Invite Steam friends", () => "F2", () => "Back"),
        ("Pause", () => "Esc", () => "Start"),
        ("Send a problem report", () => "F9", () => ""),
    };

    public static GridContainer Build()
    {
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 32);
        grid.AddThemeConstantOverride("v_separation", 6);
        foreach (var head in new[] { "Action", "Keyboard + mouse", "Gamepad" })
            grid.AddChild(new Label { Text = head, ThemeTypeVariation = UiTheme.Hint });
        foreach (var row in Rows)
        {
            Cell(grid, () => row.Label, UiTheme.Text);
            Cell(grid, row.Keyboard, UiTheme.GoldLight);
            Cell(grid, row.Gamepad, UiTheme.GoldLight);
        }
        return grid;
    }

    private static (string, Func<string>, Func<string>) Bound(string label, string action) =>
        (label, () => Bindings.KeyOf(action).Name, () => Bindings.PadOf(action).Name);

    private static string Keys(params string[] actions) =>
        string.Join(" ", Array.ConvertAll(actions, a => Bindings.KeyOf(a).Name));

    private static void Cell(Node grid, Func<string> text, Color color)
    {
        var cell = new Label { Text = text() };
        cell.AddThemeFontSizeOverride("font_size", 18);
        cell.AddThemeColorOverride("font_color", color);
        // Bindings may have changed in Settings since the page was built
        cell.VisibilityChanged += () => cell.Text = text();
        grid.AddChild(cell);
    }
}
