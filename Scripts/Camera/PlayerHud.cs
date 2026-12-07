using Godot;

namespace CoopWalk.Camera;

/// <summary>What the HUD microphone icon shows.</summary>
public enum MicState { Hidden, Muted, Open, Talking }

/// <summary>
/// One player's on-screen HUD: crosshair, the hint chip under it, the fairy card at the bottom
/// (emblem, name, flight energy), the device notice and the corner line (microphone or split-screen player).
/// It only displays what <see cref="CameraRig"/> gives it.
/// </summary>
public partial class PlayerHud : Control
{
    private const float LowEnergy = 0.2f;

    private TextureRect _crosshair;
    private PanelContainer _noticeChip;
    private Label _notice;
    private PanelContainer _hintChip;
    private Label _hint;
    private Panel _portrait;
    private TextureRect _emblem;
    private Label _name;
    private Label _flower;
    private Label _help;
    private TextureRect _wing;
    private ProgressBar _energy;
    private StyleBoxFlat _energyFill;
    private TextureRect _micIcon;
    private Label _corner;
    private Color _fairyColor = Colors.White;

    public PlayerHud()
    {
        // Anchors before entering the tree: set later on a hidden control, the size stays zero
        AnchorRight = AnchorBottom = 1f;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Theme = UiTheme.Shared;
        BuildCenter();
        BuildCard();
        BuildCorner();
        BuildNotice();
    }

    public void SetFairy(FairyType type, FairyStats stats)
    {
        _fairyColor = stats.Color;
        _emblem.Texture = GameArt.Emblem(type);
        _name.Text = stats.DisplayName;
        _flower.Text = stats.Flower;
        var ring = (StyleBoxFlat)_portrait.GetThemeStylebox("panel").Duplicate();
        ring.BgColor = stats.Color.Darkened(0.6f);
        ring.BorderColor = stats.Color;
        _portrait.AddThemeStyleboxOverride("panel", ring);
        _wing.Modulate = stats.Color.Lightened(0.2f);
    }

    public void SetEnergy(float value, float max)
    {
        _energy.MaxValue = max;
        _energy.Value = value;
        // Warn before flight cuts out
        _energyFill.BgColor = value < max * LowEnergy ? UiTheme.Danger.Lightened(0.2f) : _fairyColor;
    }

    /// <summary>The line under the crosshair. A swap target is shown in gold and tints the crosshair.</summary>
    public void SetHint(string text, bool swapTarget)
    {
        _hint.Text = text;
        _hintChip.Visible = !string.IsNullOrEmpty(text);
        _hint.AddThemeColorOverride("font_color", swapTarget ? UiTheme.Gold : UiTheme.Text);
        _crosshair.Modulate = swapTarget ? UiTheme.Gold : Colors.White;
    }

    /// <summary>The crosshair stays faint until there is something to aim at.</summary>
    public void SetAiming(bool aiming) => _crosshair.SelfModulate = new Color(1, 1, 1, aiming ? 1f : 0.25f);

    public void SetHelp(string text) => _help.Text = text;

    /// <summary>A message at the top of this view (a missing device). Empty hides it.</summary>
    public void SetNotice(string text)
    {
        _notice.Text = text;
        _noticeChip.Visible = !string.IsNullOrEmpty(text);
    }

    /// <summary>Bottom-left corner: the microphone icon, or a line of text (split-screen player).</summary>
    public void SetCorner(string text, MicState mic)
    {
        _corner.Text = text;
        _micIcon.Visible = mic != MicState.Hidden;
        // Crossed out: push-to-talk, not sending. White: open mic listening. Gold: sending
        _micIcon.Texture = mic == MicState.Muted ? GameArt.MicOff : GameArt.Mic;
        _micIcon.Modulate = mic == MicState.Talking ? UiTheme.Gold : Colors.White;
    }

    private void BuildCenter()
    {
        _crosshair = new TextureRect
        {
            Texture = GameArt.Crosshair,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _crosshair.SetAnchorsPreset(LayoutPreset.Center);
        _crosshair.OffsetLeft = -11; _crosshair.OffsetRight = 11;
        _crosshair.OffsetTop = -11; _crosshair.OffsetBottom = 11;
        AddChild(_crosshair);

        // The chip is centered under the crosshair whatever its text width
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        row.SetAnchorsPreset(LayoutPreset.CenterTop);
        row.AnchorTop = row.AnchorBottom = 0.5f;
        row.OffsetLeft = -400; row.OffsetRight = 400; row.OffsetTop = 24;
        AddChild(row);
        _hintChip = new PanelContainer { Visible = false };
        _hintChip.AddThemeStyleboxOverride("panel", Chip(10, 14, 6));
        row.AddChild(_hintChip);
        _hint = new Label();
        _hint.AddThemeFontSizeOverride("font_size", 17);
        _hintChip.AddChild(_hint);
    }

    private void BuildCard()
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 6);
        column.SetAnchorsPreset(LayoutPreset.CenterBottom);
        column.GrowVertical = GrowDirection.Begin;
        column.OffsetLeft = -400; column.OffsetRight = 400; column.OffsetBottom = -14;
        AddChild(column);

        _help = new Label { HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = UiTheme.Hint };
        _help.AddThemeFontSizeOverride("font_size", 14);
        Outline(_help);
        column.AddChild(_help);

        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        card.AddThemeStyleboxOverride("panel", Chip(16, 12, 10));
        column.AddChild(card);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        card.AddChild(row);

        _portrait = new Panel { CustomMinimumSize = new Vector2(56, 56) };
        var ring = new StyleBoxFlat();
        ring.SetCornerRadiusAll(28);
        ring.SetBorderWidthAll(3);
        _portrait.AddThemeStyleboxOverride("panel", ring);
        row.AddChild(_portrait);
        _emblem = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        _emblem.SetAnchorsPreset(LayoutPreset.FullRect);
        _emblem.OffsetLeft = _emblem.OffsetTop = 7;
        _emblem.OffsetRight = _emblem.OffsetBottom = -7;
        _portrait.AddChild(_emblem);

        var info = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        info.AddThemeConstantOverride("separation", 2);
        row.AddChild(info);
        var names = new HBoxContainer();
        names.AddThemeConstantOverride("separation", 8);
        info.AddChild(names);
        _name = new Label();
        _name.AddThemeFontSizeOverride("font_size", 22);
        names.AddChild(_name);
        _flower = new Label { ThemeTypeVariation = UiTheme.Hint, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        _flower.AddThemeFontSizeOverride("font_size", 15);
        names.AddChild(_flower);

        var energyRow = new HBoxContainer();
        energyRow.AddThemeConstantOverride("separation", 6);
        info.AddChild(energyRow);
        _wing = Icon(GameArt.Wing, 18);
        energyRow.AddChild(_wing);
        _energy = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(190, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var back = new StyleBoxFlat { BgColor = new Color(UiTheme.Night, 0.8f) };
        back.SetCornerRadiusAll(6);
        _energyFill = new StyleBoxFlat { BgColor = Colors.White };
        _energyFill.SetCornerRadiusAll(6);
        _energy.AddThemeStyleboxOverride("background", back);
        _energy.AddThemeStyleboxOverride("fill", _energyFill);
        energyRow.AddChild(_energy);
    }

    private void BuildCorner()
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        row.SetAnchorsPreset(LayoutPreset.BottomLeft);
        row.GrowVertical = GrowDirection.Begin;
        row.OffsetLeft = 14; row.OffsetBottom = -14;
        AddChild(row);
        _micIcon = Icon(GameArt.MicOff, 32);
        row.AddChild(_micIcon);
        _corner = new Label { ThemeTypeVariation = UiTheme.Hint };
        _corner.AddThemeFontSizeOverride("font_size", 15);
        Outline(_corner);
        row.AddChild(_corner);
    }

    private void BuildNotice()
    {
        // As wide as the view, so the text wraps in the narrow split-screen quarters
        _noticeChip = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _noticeChip.AddThemeStyleboxOverride("panel", Chip(10, 14, 8));
        _noticeChip.SetAnchorsPreset(LayoutPreset.TopWide);
        _noticeChip.OffsetLeft = 24; _noticeChip.OffsetRight = -24; _noticeChip.OffsetTop = 44;
        AddChild(_noticeChip);
        _notice = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _notice.AddThemeFontSizeOverride("font_size", 17);
        _notice.AddThemeColorOverride("font_color", UiTheme.GoldLight);
        _noticeChip.AddChild(_notice);
    }

    private static TextureRect Icon(Texture2D texture, int size) => new()
    {
        Texture = texture,
        CustomMinimumSize = new Vector2(size, size),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };

    private static StyleBoxFlat Chip(int radius, int marginX, int marginY)
    {
        var box = new StyleBoxFlat { BgColor = new Color(UiTheme.Night, 0.72f) };
        box.SetCornerRadiusAll(radius);
        box.ContentMarginLeft = box.ContentMarginRight = marginX;
        box.ContentMarginTop = box.ContentMarginBottom = marginY;
        return box;
    }

    private static void Outline(Label label)
    {
        label.AddThemeColorOverride("font_outline_color", UiTheme.Night);
        label.AddThemeConstantOverride("outline_size", 3);
    }
}
