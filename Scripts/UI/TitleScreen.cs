using Godot;

namespace CoopWalk.UI;

/// <summary>
/// The main menu's look: the cordel woodcut (Assets/Title) with the tagline and a slot for the home
/// buttons on its blank left side, a sheet of paper that covers that side for the other pages, and an
/// ink dock under it all for the status line and footer. It only lays out; <see cref="MainMenu"/> moves
/// its pages between the slot and the sheet.
/// </summary>
public partial class TitleScreen : VBoxContainer
{
    /// <summary>Where the home buttons go, in the art's own units.</summary>
    public Control Slot { get; } = new() { Position = new Vector2(62, 478), Size = new Vector2(450, 372) };
    /// <summary>The sheet of paper the other pages are printed on, over the art's left side.</summary>
    public PanelContainer PageSheet { get; } = new() { Visible = false };
    public MarginContainer Dock { get; } = new();

    // The art is laid out in 1600x900 units and scaled as one piece, so text stays on its paper
    private static readonly Vector2 SheetSize = new(1600, 900);
    private const float PageWidth = 780;
    private const float PageGap = 16; // around the sheet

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
        tagline.AddThemeFontOverride("font", UiTheme.Serif(400, italic: true));
        tagline.AddThemeFontSizeOverride("font_size", 22);
        tagline.AddThemeColorOverride("font_color", UiTheme.Ink);
        _sheet.AddChild(tagline);

        Slot.Theme = new Theme();
        Slot.Theme.SetFontSize("font_size", UiTheme.Item, 30);
        Slot.Theme.SetFontSize("font_size", UiTheme.Primary, 30);
        _sheet.AddChild(Slot);

        PageSheet.SetAnchorsPreset(LayoutPreset.LeftWide);
        PageSheet.OffsetTop = PageGap;
        PageSheet.OffsetBottom = -PageGap;
        _area.AddChild(PageSheet);

        var dock = new PanelContainer();
        var box = new StyleBoxFlat { BgColor = UiTheme.Ink };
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
        PageSheet.OffsetLeft = Mathf.Max(_sheet.Position.X, 0) + PageGap;
        PageSheet.OffsetRight = PageSheet.OffsetLeft + PageWidth;
    }
}
