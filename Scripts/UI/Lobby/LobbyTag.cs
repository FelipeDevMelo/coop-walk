using Godot;

namespace CoopWalk.UI;

/// <summary>
/// A player's name over the fairy they look at: a paper ticket with a corner in their own ink, printed the
/// other way round (light on their ink) once they have chosen. Its position is the middle of its bottom edge.
/// </summary>
public partial class LobbyTag : Control
{
    public LobbyPlayer Player { get; set; }

    private const int FontSize = 20;
    private const float High = 38, Block = 40;
    private static readonly Font Font = UiTheme.Bold;

    public override void _Draw()
    {
        var ink = LobbyView.PlayerInks[Player.Number - 1];
        float width = Block + Font.GetStringSize(Player.Name, HorizontalAlignment.Left, -1, FontSize).X + 26;
        var at = new Vector2(-width / 2, -High - 14);

        Vector2[] Ticket(float grow) => new[]
        {
            at + new Vector2(-grow, -grow), at + new Vector2(width + grow, 1 - grow), at + new Vector2(width - 1 + grow, High + grow),
            at + new Vector2(width / 2 + 10 + grow, High + grow), at + new Vector2(width / 2, High + 12 + grow * 1.5f),
            at + new Vector2(width / 2 - 10 - grow, High + grow), at + new Vector2(1 - grow, High - 1 + grow),
        };
        if (Player.Here) DrawColoredPolygon(Ticket(6.5f), UiTheme.Cream); // yours stands out
        DrawColoredPolygon(Ticket(3.5f), UiTheme.Ink);
        DrawColoredPolygon(Ticket(0), Player.Ready ? ink : UiTheme.Paper);
        DrawColoredPolygon(new[] { at, at + new Vector2(Block - 4, 0), at + new Vector2(Block - 9, High), at + new Vector2(1, High - 1) }, Player.Ready ? UiTheme.Ink : ink);
        float line = (High + Font.GetAscent(FontSize) - Font.GetDescent(FontSize)) / 2;
        DrawString(Font, at + new Vector2(11, line), Player.Number.ToString(), fontSize: FontSize, modulate: UiTheme.Cream);
        DrawString(Font, at + new Vector2(Block + 8, line), Player.Name, fontSize: FontSize, modulate: Player.Ready ? UiTheme.Cream : UiTheme.Ink);
    }
}
