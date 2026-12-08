using Godot;

namespace CoopWalk.UI;

/// <summary>
/// The home page's look: the cordel woodcut (Assets/Title) with the tagline and a slot for the home
/// buttons on its blank left side, and a dark dock under it for the status line and footer.
/// It only lays out; <see cref="MainMenu"/> moves its pages and footer in and out.
/// </summary>
public partial class TitleScreen : VBoxContainer
{
    /// <summary>Where the home buttons go, in the art's own units.</summary>
    public Control Slot { get; } = new() { Position = new Vector2(62, 478), Size = new Vector2(450, 372) };
    public MarginContainer Dock { get; } = new();

    // The art is laid out in 1600x900 units and scaled as one piece, so text stays on its paper
    private static readonly Vector2 SheetSize = new(1600, 900);
    private static readonly Color Ink = new("14202b");
    private static readonly Color Paper = new("dfe1d6");

    private readonly Control _area = new() { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
    private readonly Control _sheet = new() { Size = SheetSize };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddThemeConstantOverride("separation", 0);

        AddChild(_area);
        var margin = new ColorRect { Color = new Color("b9bdb6") };
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        _area.AddChild(margin);
        _area.AddChild(_sheet);
        _sheet.AddChild(new TextureRect
        {
            // Before Size: otherwise the texture's own pixels are the minimum size
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = GameArt.Title,
            Size = SheetSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
        });

        var tagline = new Label
        {
            Text = "Four flower fairies, one dying forest. A co-op adventure for 2 to 4 players.",
            Position = new Vector2(94, 400),
            Size = new Vector2(440, 70),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        tagline.AddThemeFontOverride("font", Serif(400, italic: true));
        tagline.AddThemeFontSizeOverride("font_size", 22);
        tagline.AddThemeColorOverride("font_color", Ink);
        _sheet.AddChild(tagline);

        Slot.Theme = CreateTheme();
        _sheet.AddChild(Slot);

        var dock = new PanelContainer();
        var box = new StyleBoxFlat { BgColor = UiTheme.Night };
        box.ContentMarginLeft = box.ContentMarginRight = 24;
        box.ContentMarginTop = box.ContentMarginBottom = 8;
        dock.AddThemeStyleboxOverride("panel", box);
        dock.AddChild(Dock);
        AddChild(dock);

        _area.Resized += Fit;
        Fit();
    }

    private void Fit()
    {
        float scale = Mathf.Min(_area.Size.X / SheetSize.X, _area.Size.Y / SheetSize.Y);
        _sheet.Scale = new Vector2(scale, scale);
        _sheet.Position = (_area.Size - SheetSize * scale) / 2;
    }

    /// <summary>Ink on paper; the chosen button is printed the other way round.</summary>
    private static Theme CreateTheme()
    {
        var theme = new Theme { DefaultFont = Serif(700), DefaultFontSize = 30 };
        theme.SetTypeVariation(UiTheme.Primary, "Button");
        var plain = new StyleBoxEmpty();
        // The flower sits in the left margin and the point in the right one; only the middle stretches
        var chosen = new StyleBoxTexture { Texture = GameArt.TitleSelector };
        chosen.TextureMarginLeft = 52;
        chosen.TextureMarginRight = 40;
        foreach (StyleBox style in new StyleBox[] { plain, chosen })
        {
            style.ContentMarginLeft = 54;
            style.ContentMarginRight = 40;
            style.ContentMarginTop = style.ContentMarginBottom = 4;
        }
        foreach (var type in new[] { "Button", UiTheme.Primary })
        {
            theme.SetStylebox("normal", type, plain);
            foreach (var state in new[] { "hover", "pressed", "hover_pressed", "focus" })
                theme.SetStylebox(state, type, chosen);
            theme.SetColor("font_color", type, Ink);
            foreach (var state in new[] { "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
                theme.SetColor(state, type, Paper);
            theme.SetConstant("align_to_largest_stylebox", type, 1);
        }
        return theme;
    }

    // A system font: no font file to license or ship, with the engine's own as fallback
    private static SystemFont Serif(int weight, bool italic = false) => new()
    {
        FontNames = new[] { "Georgia", "serif" },
        FontWeight = weight,
        FontItalic = italic,
    };
}
