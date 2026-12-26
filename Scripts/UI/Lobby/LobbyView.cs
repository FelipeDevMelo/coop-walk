using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CoopWalk.UI;

/// <summary>One player in the lobby: who they are, the fairy they look at and whether they chose her.</summary>
public sealed record LobbyPlayer(int Number, string Name, FairyType Fairy, bool Ready);

/// <summary>
/// The lobby screen, where players choose their fairies before the game: the stage with the four fairies
/// and, under each, her booklet hanging from a string, the way cordel is sold at the fair. Players' names
/// float over the fairy they look at; the first to confirm gets her, and her booklet is stamped.
/// It only shows what <see cref="Show"/> is told.
/// </summary>
public partial class LobbyView : Node
{
    /// <summary>The inks that tell the players apart, in the order they came in.</summary>
    public static readonly Color[] PlayerInks = { UiTheme.Red, UiTheme.Gold, UiTheme.Green, new("7d4e8c") };

    private static readonly Vector2 Sheet = new(1600, 900); // laid out in these units and scaled as one piece
    private const float StringY = 634;

    public FairyStage Stage { get; } = new() { Name = "Stage" };

    private readonly Control _sheet = new() { Size = Sheet, Theme = UiTheme.Shared };
    private readonly LobbyBooklet[] _booklets = new LobbyBooklet[FairyCatalog.Count];
    private readonly Control _tags = new();
    private Label _count, _message, _help;
    private Control _messageRibbon;

    public override void _Ready()
    {
        AddChild(Stage);
        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        layer.AddChild(_sheet);

        var title = UiTheme.AddLabel(_sheet, "Choose your fairy", UiTheme.Header, wrap: false);
        title.Position = new Vector2(56, 34);
        title.AddThemeFontSizeOverride("font_size", 54);
        title.AddThemeColorOverride("font_color", UiTheme.Cream);
        title.AddThemeConstantOverride("shadow_offset_x", 3);
        title.AddThemeConstantOverride("shadow_offset_y", 3);
        _help = UiTheme.AddLabel(_sheet, "Left / Right: look    Enter / A: choose    Esc / B: back", UiTheme.Floating, wrap: false);
        _help.Position = new Vector2(60, 104);
        _help.AddThemeFontSizeOverride("font_size", 19);
        _count = UiTheme.AddLabel(_sheet, "", UiTheme.Floating, wrap: false);
        _count.Position = new Vector2(1144, 48);
        _count.Size = new Vector2(400, 60);
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        _count.AddThemeFontSizeOverride("font_size", 22);

        _sheet.AddChild(new LobbyString { Position = new Vector2(0, StringY), Size = new Vector2(Sheet.X, 40) });
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var booklet = _booklets[i] = new LobbyBooklet { Fairy = (FairyType)i };
            _sheet.AddChild(booklet);
            float x = 58 + i * 378;
            booklet.Position = new Vector2(x, StringY + LobbyString.Sag(x + LobbyBooklet.Width / 2) + 8);
        }
        _sheet.AddChild(_tags);

        _messageRibbon = new PanelContainer { Position = new Vector2(520, 128), Size = new Vector2(560, 64) };
        _messageRibbon.AddThemeStyleboxOverride("panel", UiTheme.Strip(8));
        _message = UiTheme.AddLabel(_messageRibbon, "", UiTheme.Header, wrap: false);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.AddThemeColorOverride("font_color", UiTheme.Cream);
        _message.AddThemeFontSizeOverride("font_size", 32);
        _sheet.AddChild(_messageRibbon);

        GetViewport().SizeChanged += Fit;
        Fit();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    /// <summary>Shows who is here and what each one is choosing; countdown is null until everyone is ready.</summary>
    public void Show(IReadOnlyList<LobbyPlayer> players, int? countdown = null, bool atOnce = false)
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var fairy = (FairyType)i;
            var owner = players.FirstOrDefault(p => p.Ready && p.Fairy == fairy);
            bool watched = players.Any(p => !p.Ready && p.Fairy == fairy);
            Stage.SetLife(fairy, owner != null ? 1 : watched ? 0.45f : 0, atOnce);
            _booklets[i].Show(owner, watched, bot: countdown != null && owner == null);
        }
        _count.Text = Loc.T("{0} of {1} players", players.Count, FairyCatalog.Count)
            + (players.Count < FairyCatalog.Count ? "\n" + Loc.T("F2: invite friends") : "");
        _messageRibbon.Visible = countdown != null;
        _help.Visible = countdown == null;
        if (countdown != null) _message.Text = Loc.T("The walk starts in {0}", countdown.Value);
        PlaceTags(players);
    }

    private void PlaceTags(IReadOnlyList<LobbyPlayer> players)
    {
        foreach (var old in _tags.GetChildren()) old.Free();
        foreach (var group in players.GroupBy(p => p.Fairy))
        {
            // Over her head, one above the other when several look at the same fairy
            var head = _sheet.GetTransform().AffineInverse() * Stage.OnScreen(group.Key, TagHeight(group.Key));
            int row = 0;
            foreach (var player in group.OrderByDescending(p => p.Ready).ThenBy(p => p.Number))
                _tags.AddChild(new LobbyTag { Player = player, Position = head + new Vector2(0, -row++ * 46) });
        }
    }

    // The top of each model with her flowers and halo, before the stage's scale
    private static float TagHeight(FairyType fairy) => fairy switch
    {
        FairyType.Heavy => 2.08f, FairyType.Small => 1.95f, FairyType.Swift => 2.05f, _ => 2.2f,
    };

    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        float scale = Mathf.Min(size.X / Sheet.X, size.Y / Sheet.Y);
        _sheet.Scale = Vector2.One * scale;
        _sheet.Position = (size - Sheet * scale) / 2;
    }
}
