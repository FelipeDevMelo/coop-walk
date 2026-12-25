using Godot;

namespace CoopWalk.UI;

/// <summary>
/// The look shared by every menu and the HUD, after the title screen's cordel woodcut: ink on paper with red
/// and ipe yellow as second inks, on the hand-cut frames of Assets/Ui (tools/art/make_ui.py). Whatever has the
/// focus is printed the other way round, light on ink, so menus work without a mouse. Form controls are in
/// <see cref="UiRows"/>.
/// </summary>
public static class UiTheme
{
    public static readonly Color Ink = new("14202b");
    public static readonly Color Paper = new("dfe1d6");
    public static readonly Color Cream = new("f4efdc");
    public static readonly Color Gold = new("e0a11b");
    public static readonly Color Red = new("a8442f");
    public static readonly Color Green = new("5c7f3a");
    /// <summary>Secondary text on paper, and the same on ink.</summary>
    public static readonly Color Muted = new("46525c");
    public static readonly Color MutedOnInk = new("b4bab3");

    /// <summary>Button variations: a line of a menu, the page's main action, a dangerous one, the open tab.</summary>
    public const string Item = "MenuItem";
    public const string Primary = "PrimaryItem";
    public const string DangerItem = "DangerItem";
    public const string OpenTab = "OpenTab";
    public const string Header = "HeaderLabel";
    public const string Hint = "HintLabel";
    public const string HintOnInk = "HintOnInkLabel";
    /// <summary>Text straight over the game: light with a thin ink outline.</summary>
    public const string Floating = "FloatingLabel";
    public const string MeterOn = "MeterOn";

    /// <summary>One theme instance for every HUD and menu (Theme resources are shared, not copied).</summary>
    public static Theme Shared => _shared ??= Create();
    private static Theme _shared;

    /// <summary>The bold face, also used by the tags in the 3D world.</summary>
    public static Font Bold { get; } = Serif(700);

    // A system font: no font file to license or ship, with the engine's own as fallback
    public static SystemFont Serif(int weight, bool italic = false) => new()
    {
        FontNames = new[] { "Georgia", "serif" },
        FontWeight = weight,
        FontItalic = italic,
    };

    private static Theme Create()
    {
        var theme = new Theme { DefaultFont = Serif(400), DefaultFontSize = 19 };
        AddLabels(theme);
        AddButtons(theme);
        AddFields(theme);
        AddBars(theme);
        theme.SetStylebox("panel", "PanelContainer", Frame("panel", 40, 44, 38));
        theme.SetStylebox("separator", "HSeparator", Margins(new StyleBoxTexture { Texture = GameArt.Ui("rule") }, 0, 0, 5));
        theme.SetConstant("separation", "HSeparator", 18);
        return theme;
    }

    /// <summary>A dimmed screen behind a menu, which also keeps clicks from the game underneath.</summary>
    public static ColorRect Backdrop(float alpha)
    {
        var rect = new ColorRect { Color = new Color(Ink, alpha), MouseFilter = Control.MouseFilterEnum.Stop };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }

    /// <summary>A nine-patch from Assets/Ui: its corners stay put and its sides repeat.</summary>
    public static StyleBoxTexture Frame(string art, float corner, float marginX, float marginY)
    {
        var box = Stretched(GameArt.Ui(art), corner, corner, marginX, marginX, marginY);
        box.TextureMarginTop = box.TextureMarginBottom = corner;
        box.AxisStretchHorizontal = box.AxisStretchVertical = StyleBoxTexture.AxisStretchMode.TileFit;
        return box;
    }

    /// <summary>The ribbon under short messages over the game.</summary>
    public static StyleBoxTexture Strip(float marginY) => Stretched(GameArt.Ui("strip"), 24, 24, 32, 32, marginY);

    public static Button AddButton(Node parent, string text, System.Action onPressed, string variation = Item)
    {
        var button = new Button { Text = text, ThemeTypeVariation = variation, CustomMinimumSize = new Vector2(420, 48) };
        button.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        button.Alignment = HorizontalAlignment.Left; // flush left, like the lines of a printed booklet
        button.Pressed += onPressed;
        parent.AddChild(button);
        return button;
    }

    /// <summary>Wrapping labels need a width from their parent (a VBox); inside an HBox pass wrap: false.</summary>
    public static Label AddLabel(Node parent, string text, string variation = "", bool wrap = true)
    {
        var label = new Label
        {
            Text = text,
            ThemeTypeVariation = variation,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
        };
        parent.AddChild(label);
        return label;
    }

    // ---------------------------------------------------------------- the theme's parts

    private static void AddLabels(Theme theme)
    {
        theme.SetColor("font_color", "Label", Ink);
        Variation(theme, Header, "Label", 36, Ink);
        theme.SetFont("font", Header, Bold);
        // The second ink, printed slightly off like the title
        theme.SetColor("font_shadow_color", Header, Red);
        theme.SetConstant("shadow_offset_x", Header, 2);
        theme.SetConstant("shadow_offset_y", Header, 2);
        Variation(theme, Hint, "Label", 16, Muted);
        Variation(theme, HintOnInk, "Label", 16, MutedOnInk);
        Variation(theme, Floating, "Label", 16, Paper);
        theme.SetColor("font_outline_color", Floating, new Color(Ink, 0.9f));
        theme.SetConstant("outline_size", Floating, 4);
    }

    private static void AddButtons(Theme theme)
    {
        // Boxed: pickers, tabs, key bindings, the footer
        foreach (var type in new[] { "Button", "OptionButton" })
        {
            ButtonBoxes(theme, type, Frame("box", 12, 16, 9), Frame("box_ink", 12, 16, 9), Ink);
            theme.SetConstant("h_separation", type, 10);
        }
        theme.SetIcon("arrow", "OptionButton", GameArt.Ui("arrow"));
        theme.SetConstant("modulate_arrow", "OptionButton", 1);
        theme.SetConstant("arrow_margin", "OptionButton", 14);
        theme.SetTypeVariation(OpenTab, "Button");
        ButtonBoxes(theme, OpenTab, Frame("box_red", 12, 16, 9), Frame("box_ink", 12, 16, 9), Paper);

        // Lines of a menu: plain text until chosen, then the title's pennant
        var chosen = Pennant(GameArt.TitleSelector);
        ItemButton(theme, Item, Margins(new StyleBoxEmpty(), 54, 40, 4), chosen, Ink);
        ItemButton(theme, Primary, Pennant(GameArt.Ui("pennant_gold")), chosen, Ink);
        ItemButton(theme, DangerItem, Pennant(GameArt.Ui("pennant_red")), chosen, Paper);

        var bare = Margins(new StyleBoxEmpty(), 4, 4, 4);
        ButtonBoxes(theme, "CheckButton", bare, bare, Ink);
        theme.SetStylebox("focus", "CheckButton", Frame("box_focus", 12, 4, 4));
        foreach (var suffix in new[] { "", "_disabled", "_mirrored", "_disabled_mirrored" })
        {
            theme.SetIcon("checked" + suffix, "CheckButton", GameArt.Ui("toggle_on"));
            theme.SetIcon("unchecked" + suffix, "CheckButton", GameArt.Ui("toggle_off"));
        }
    }

    private static void AddFields(Theme theme)
    {
        foreach (var type in new[] { "LineEdit", "TextEdit" })
        {
            theme.SetStylebox("normal", type, Frame("box", 12, 16, 9));
            theme.SetStylebox("focus", type, Frame("box_focus", 12, 16, 9));
            theme.SetColor("font_color", type, Ink);
            theme.SetColor("font_placeholder_color", type, Muted);
            theme.SetColor("caret_color", type, Ink);
            theme.SetColor("font_selected_color", type, Ink);
            theme.SetColor("selection_color", type, new Color(Gold, 0.6f));
        }
        theme.SetStylebox("panel", "PopupMenu", Frame("box", 12, 10, 10));
        theme.SetStylebox("hover", "PopupMenu", Flat(Ink));
        theme.SetColor("font_color", "PopupMenu", Ink);
        theme.SetColor("font_hover_color", "PopupMenu", Paper);
        theme.SetFontSize("font_size", "PopupMenu", 18);
        theme.SetConstant("v_separation", "PopupMenu", 10);
        theme.SetIcon("radio_checked", "PopupMenu", GameArt.Ui("radio_on"));
        theme.SetIcon("radio_unchecked", "PopupMenu", GameArt.Ui("radio_off"));
    }

    private static void AddBars(Theme theme)
    {
        var line = Flat(Muted);
        line.ContentMarginTop = line.ContentMarginBottom = 2;
        var filled = Flat(Ink);
        filled.ContentMarginTop = filled.ContentMarginBottom = 2;
        theme.SetStylebox("slider", "HSlider", line);
        theme.SetStylebox("grabber_area", "HSlider", filled);
        theme.SetStylebox("grabber_area_highlight", "HSlider", filled);
        theme.SetIcon("grabber", "HSlider", GameArt.Ui("grabber"));
        theme.SetIcon("grabber_disabled", "HSlider", GameArt.Ui("grabber"));
        theme.SetIcon("grabber_highlight", "HSlider", GameArt.Ui("grabber_focus"));

        var track = Flat(new Color(Ink, 0.15f));
        track.ContentMarginLeft = track.ContentMarginRight = 5;
        theme.SetStylebox("scroll", "VScrollBar", track);
        foreach (var (state, color) in new[] { ("grabber", Ink), ("grabber_highlight", Red), ("grabber_pressed", Red) })
            theme.SetStylebox(state, "VScrollBar", Flat(color));

        theme.SetStylebox("background", "ProgressBar", Flat(new Color(Ink, 0.2f)));
        theme.SetStylebox("fill", "ProgressBar", Flat(Muted));
        theme.SetTypeVariation(MeterOn, "ProgressBar");
        theme.SetStylebox("fill", MeterOn, Flat(Green));
    }

    private static void ItemButton(Theme theme, string name, StyleBox normal, StyleBox chosen, Color font)
    {
        theme.SetTypeVariation(name, "Button");
        ButtonBoxes(theme, name, normal, chosen, font);
        theme.SetFont("font", name, Bold);
        theme.SetFontSize("font_size", name, 25);
        theme.SetConstant("align_to_largest_stylebox", name, 1);
    }

    private static void ButtonBoxes(Theme theme, string type, StyleBox normal, StyleBox chosen, Color font)
    {
        theme.SetStylebox("normal", type, normal);
        theme.SetStylebox("disabled", type, normal);
        foreach (var state in new[] { "hover", "pressed", "hover_pressed", "focus" })
            theme.SetStylebox(state, type, chosen);
        theme.SetColor("font_color", type, font);
        theme.SetColor("font_disabled_color", type, new Color(font, 0.45f));
        foreach (var state in new[] { "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
            theme.SetColor(state, type, Paper);
    }

    // The flower sits in the left margin and the point in the right one; only the middle stretches
    private static StyleBoxTexture Pennant(Texture2D art) => Stretched(art, 52, 40, 54, 40, 4);

    private static StyleBoxTexture Stretched(Texture2D art, float left, float right, float marginLeft, float marginRight, float marginY) =>
        Margins(new StyleBoxTexture { Texture = art, TextureMarginLeft = left, TextureMarginRight = right }, marginLeft, marginRight, marginY);

    private static T Margins<T>(T box, float left, float right, float vertical) where T : StyleBox
    {
        box.ContentMarginLeft = left;
        box.ContentMarginRight = right;
        box.ContentMarginTop = box.ContentMarginBottom = vertical;
        return box;
    }

    private static StyleBoxFlat Flat(Color color) => new() { BgColor = color };

    private static void Variation(Theme theme, string name, string baseType, int size, Color color)
    {
        theme.SetTypeVariation(name, baseType);
        theme.SetFontSize("font_size", name, size);
        theme.SetColor("font_color", name, color);
    }
}
