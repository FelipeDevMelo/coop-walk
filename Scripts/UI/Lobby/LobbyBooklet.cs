using Godot;

namespace CoopWalk.UI;

/// <summary>
/// A fairy's booklet in the lobby: her emblem, name and flower, and what she does. The one who chose her is
/// stamped on it.
/// </summary>
public partial class LobbyBooklet : Control
{
    public const float Width = 350, Height = 206;

    public FairyType Fairy { get; set; }

    private PanelContainer _paper, _stamp;
    private Label _stampText, _state;

    private static readonly (string Name, string Does)[] Texts =
    {
        ("Jaru", "Strong. Lifts and throws stones, and clings to spiny walls."),
        ("Sumare", "Tiny. Fits through small gaps and rides animals."),
        ("Ipe", "Fast. Dashes through the air and makes plants grow."),
        ("Irupe", "Carries the moonlight, which reveals hidden things."),
    };

    public override void _Ready()
    {
        Size = new Vector2(Width, Height);
        PivotOffset = new Vector2(Width / 2, 0);
        // Hung by hand: none is quite straight
        RotationDegrees = new[] { -1.1f, 0.7f, -0.6f, 1.2f }[(int)Fairy];

        _paper = new PanelContainer { Size = Size };
        _paper.AddThemeStyleboxOverride("panel", UiTheme.Frame("panel", 40, 30, 30));
        AddChild(_paper);
        var (name, does) = Texts[(int)Fairy];
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        _paper.AddChild(column);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 14);
        column.AddChild(top);
        top.AddChild(new TextureRect
        {
            Texture = GameArt.Emblem(Fairy), CustomMinimumSize = new Vector2(74, 74),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        });
        var names = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        names.AddThemeConstantOverride("separation", 0);
        top.AddChild(names);
        UiTheme.AddLabel(names, name, UiTheme.Header, wrap: false);
        UiTheme.AddLabel(names, FairyCatalog.Get(Fairy).Flower, UiTheme.Hint, wrap: false);
        UiTheme.AddLabel(column, does).AddThemeFontSizeOverride("font_size", 17);

        foreach (float x in new[] { 46f, Width - 46 })
            AddChild(new TextureRect
            {
                Texture = GameArt.Ui("peg"), Position = new Vector2(x - 11, -28), Size = new Vector2(22, 54),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            });

        _stamp = new PanelContainer { Position = new Vector2(Width - 134, Height - 60), RotationDegrees = -8 };
        _stamp.AddThemeStyleboxOverride("panel", UiTheme.Frame("box_focus", 12, 14, 5));
        _stampText = UiTheme.AddLabel(_stamp, "Ready", wrap: false);
        _stampText.AddThemeFontOverride("font", UiTheme.Bold);
        _stampText.AddThemeFontSizeOverride("font_size", 20);
        _stampText.AddThemeColorOverride("font_color", UiTheme.Red);
        AddChild(_stamp);
        _state = UiTheme.AddLabel(this, "", UiTheme.Hint, wrap: false);
        _state.Position = new Vector2(Width - 126, Height - 54);
        _state.Size = new Vector2(90, 24);
        _state.HorizontalAlignment = HorizontalAlignment.Right;
    }

    public void Show(LobbyPlayer owner, bool watched, bool bot)
    {
        _stamp.Visible = owner != null;
        _state.Text = owner != null ? "" : bot ? "Bot" : "Free";
        // Old paper until someone picks it up
        _paper.SelfModulate = owner != null || watched ? Colors.White : new Color("a9aca6");
    }
}
