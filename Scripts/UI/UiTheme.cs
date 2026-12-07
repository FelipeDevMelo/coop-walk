using Godot;

namespace CoopWalk.UI;

/// <summary>
/// The look shared by every menu (forest greens with ipe-flower gold), built in code like the rest
/// of the UI, plus small helpers so menus read as a list of labels and buttons.
/// Gamepad and keyboard focus is drawn as a gold outline, so menus work without a mouse.
/// </summary>
public static class UiTheme
{
    public static readonly Color Night = new(0.04f, 0.08f, 0.06f);
    public static readonly Color Forest = new(0.10f, 0.20f, 0.14f);
    public static readonly Color Leaf = new(0.18f, 0.33f, 0.24f);
    public static readonly Color LeafLight = new(0.25f, 0.45f, 0.32f);
    public static readonly Color Gold = new(0.98f, 0.78f, 0.25f);
    public static readonly Color GoldLight = new(1.00f, 0.86f, 0.45f);
    public static readonly Color Text = new(0.95f, 0.96f, 0.90f);
    public static readonly Color Muted = new(0.68f, 0.76f, 0.68f);
    public static readonly Color Danger = new(0.72f, 0.26f, 0.22f);

    public const string Primary = "PrimaryButton";
    public const string DangerButton = "DangerButton";
    public const string Title = "TitleLabel";
    public const string Header = "HeaderLabel";
    public const string Hint = "HintLabel";

    /// <summary>One theme instance for every HUD and menu (Theme resources are shared, not copied).</summary>
    public static Theme Shared => _shared ??= Create();
    private static Theme _shared;

    public static Theme Create()
    {
        var theme = new Theme { DefaultFontSize = 20 };

        foreach (var type in new[] { "Button", "OptionButton" })
        {
            ButtonColors(theme, type, Leaf, LeafLight, Forest, Text);
            theme.SetConstant("h_separation", type, 10);
            theme.SetConstant("icon_max_width", type, 28);
        }
        theme.SetTypeVariation(Primary, "Button");
        ButtonColors(theme, Primary, Gold, GoldLight, new Color(0.85f, 0.64f, 0.15f), Night, focus: Text);
        theme.SetTypeVariation(DangerButton, "Button");
        ButtonColors(theme, DangerButton, Danger, Danger.Lightened(0.15f), Danger.Darkened(0.2f), Text);

        theme.SetStylebox("normal", "LineEdit", Box(Night, 8, border: Leaf));
        theme.SetStylebox("focus", "LineEdit", Box(Colors.Transparent, 8, border: Gold, borderWidth: 3));
        theme.SetColor("font_color", "LineEdit", Text);
        theme.SetColor("font_placeholder_color", "LineEdit", Muted);

        foreach (var state in new[] { "normal", "focus" })
            theme.SetStylebox(state, "TextEdit", theme.GetStylebox(state, "LineEdit"));
        theme.SetColor("font_color", "TextEdit", Text);
        theme.SetColor("font_placeholder_color", "TextEdit", Muted);

        theme.SetStylebox("panel", "PanelContainer", Box(new Color(Forest, 0.96f), 18, margin: 32));
        theme.SetStylebox("panel", "PopupMenu", Box(Forest, 8, border: Leaf, margin: 6));
        theme.SetStylebox("hover", "PopupMenu", Box(LeafLight, 6));
        theme.SetColor("font_color", "PopupMenu", Text);
        theme.SetColor("font_hover_color", "PopupMenu", Text);
        theme.SetFontSize("font_size", "PopupMenu", 18);
        theme.SetConstant("icon_max_width", "PopupMenu", 28);
        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = new Color(Leaf, 0.8f), Thickness = 2 });
        theme.SetConstant("separation", "HSeparator", 18);

        theme.SetColor("font_color", "Label", Text);
        Variation(theme, Title, "Label", 72, Gold);
        theme.SetColor("font_outline_color", Title, Night);
        theme.SetConstant("outline_size", Title, 10);
        Variation(theme, Header, "Label", 32, Gold);
        Variation(theme, Hint, "Label", 16, Muted);
        return theme;
    }

    /// <summary>A full-screen vertical gradient, darker at the bottom, behind menus.</summary>
    public static TextureRect Backdrop(float alpha)
    {
        var gradient = new Gradient
        {
            Colors = new[] { new Color(Forest, alpha), new Color(Night, alpha) },
            Offsets = new[] { 0f, 1f },
        };
        var rect = new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = gradient, FillTo = new Vector2(0, 1), Width = 8, Height = 256 },
            StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Stop, // the game underneath must not get clicks
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }

    public static Button AddButton(Node parent, string text, System.Action onPressed, string variation = "")
    {
        var button = new Button { Text = text, ThemeTypeVariation = variation, CustomMinimumSize = new Vector2(0, 52) };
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

    /// <summary>A "Name: [control]" row, the label in a fixed-width column so rows line up.</summary>
    public static T AddRow<T>(Node parent, string label, T control) where T : Control
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(210, 0), ThemeTypeVariation = Hint });
        control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(control);
        parent.AddChild(row);
        return control;
    }

    /// <summary>
    /// A labelled percentage slider; the value is the percentage divided by 100. It reads the value
    /// again whenever it is shown, since another menu's copy of the page may have changed it.
    /// </summary>
    public static void AddPercentSlider(Node parent, string label, int min, int max, System.Func<float> read, System.Action<float> apply)
    {
        var slider = AddRow(parent, label, new HSlider
        {
            MinValue = min, MaxValue = max, Step = 5, Value = read() * 100,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(0, 24),
        });
        var number = new Label { Text = $"{slider.Value}%", CustomMinimumSize = new Vector2(60, 0) };
        slider.GetParent().AddChild(number);
        slider.VisibilityChanged += () =>
        {
            slider.SetValueNoSignal(read() * 100);
            number.Text = $"{slider.Value}%";
        };
        slider.ValueChanged += v =>
        {
            number.Text = $"{v}%";
            apply((float)v / 100f);
        };
    }

    /// <summary>A labelled on/off switch that reads its value again whenever it is shown.</summary>
    public static void AddToggle(Node parent, string label, System.Func<bool> read, System.Action<bool> apply)
    {
        var toggle = AddRow(parent, label, new CheckButton { ButtonPressed = read() });
        toggle.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        toggle.VisibilityChanged += () => toggle.SetPressedNoSignal(read());
        toggle.Toggled += on => apply(on);
    }

    private static void ButtonColors(Theme theme, string type, Color normal, Color hover, Color pressed, Color font, Color? focus = null)
    {
        theme.SetStylebox("normal", type, Box(normal, 10));
        theme.SetStylebox("hover", type, Box(hover, 10));
        theme.SetStylebox("pressed", type, Box(pressed, 10));
        theme.SetStylebox("hover_pressed", type, Box(pressed, 10));
        theme.SetStylebox("disabled", type, Box(new Color(normal, 0.35f), 10));
        theme.SetStylebox("focus", type, Box(Colors.Transparent, 10, border: focus ?? Gold, borderWidth: 3));
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
            theme.SetColor(state, type, font);
        theme.SetColor("font_disabled_color", type, new Color(font, 0.4f));
    }

    private static void Variation(Theme theme, string name, string baseType, int size, Color color)
    {
        theme.SetTypeVariation(name, baseType);
        theme.SetFontSize("font_size", name, size);
        theme.SetColor("font_color", name, color);
    }

    private static StyleBoxFlat Box(Color color, int radius, Color? border = null, int borderWidth = 2, int margin = 0)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetCornerRadiusAll(radius);
        if (border is { } b)
        {
            box.BorderColor = b;
            box.SetBorderWidthAll(borderWidth);
        }
        box.ContentMarginLeft = box.ContentMarginRight = margin > 0 ? margin : 20;
        box.ContentMarginTop = box.ContentMarginBottom = margin > 0 ? margin : 10;
        return box;
    }
}
