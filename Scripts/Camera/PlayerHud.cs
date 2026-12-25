using Godot;

namespace CoopWalk.Camera;

/// <summary>What the HUD microphone icon shows.</summary>
public enum MicState { Hidden, Muted, Open, Talking }

/// <summary>
/// One player's on-screen HUD: crosshair, the hint chip under it, the fairy card at the bottom
/// (emblem, name, flight energy) printed on paper like the menus, the device notice and the corner line (microphone or split-screen player).
/// It only displays what <see cref="CameraRig"/> gives it.
/// </summary>
public partial class PlayerHud : Control
{
    private const float LowEnergy = 0.2f;
    private const int HintSize = 17;
    private const float CompactHeight = 420; // views shorter than this (split-screen quarters) get a smaller card
    private const float CompactScale = 0.75f;

    private TextureRect _crosshair;
    private PanelContainer _noticeChip;
    private Label _notice;
    private PanelContainer _hintChip;
    private Label _hint;
    private TextureRect _emblem;
    private Control _card;
    private Label _name;
    private Label _flower;
    private Label _help;
    private string _hintText = "";
    private float _hintRoom;
    private ProgressBar _energy;
    private StyleBoxFlat _energyFill;
    private TextureRect _micIcon;
    private Control _micSeal;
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
        Resized += FitView;
        _card.Resized += FitView;
        FitView();
    }

    private void FitView()
    {
        bool compact = Size.Y > 0 && Size.Y < CompactHeight;
        _card.PivotOffset = new Vector2(_card.Size.X / 2, _card.Size.Y); // shrinks toward the bottom edge
        _card.Scale = Vector2.One * (compact ? CompactScale : 1f);
        // The corner line wraps in the room those views leave beside the card
        _corner.AutowrapMode = compact ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        float room = (Size.X - _card.Size.X * CompactScale) / 2 - 24;
        _corner.CustomMinimumSize = new Vector2(compact ? Mathf.Max(room, 60) : 0, 0);
    }

    public void SetFairy(FairyType type, FairyStats stats)
    {
        _fairyColor = stats.Color;
        _emblem.Texture = GameArt.Emblem(type);
        _name.Text = stats.DisplayName;
        _flower.Text = stats.Flower;
    }

    public void SetEnergy(float value, float max)
    {
        _energy.MaxValue = max;
        _energy.Value = value;
        // Warn before flight cuts out
        _energyFill.BgColor = value < max * LowEnergy ? UiTheme.Red.Lightened(0.15f) : _fairyColor;
    }

    /// <summary>The line under the crosshair. A swap target is shown in gold and tints the crosshair.</summary>
    public void SetHint(string text, bool swapTarget)
    {
        FitHint(text ?? "");
        _hintChip.Visible = _hintText != "";
        _hint.AddThemeColorOverride("font_color", swapTarget ? UiTheme.Gold : UiTheme.Cream);
        _crosshair.Modulate = swapTarget ? UiTheme.Gold : Colors.White;
    }

    /// <summary>One line when it fits, wrapped to the view when not (split-screen quarters are narrow).</summary>
    private void FitHint(string text)
    {
        if (text == _hintText && Size.X == _hintRoom) return;
        (_hintText, _hintRoom) = (text, Size.X);
        float width = _hint.GetThemeFont("font").GetStringSize(Tr(text), fontSize: HintSize).X;
        float room = Size.X - 110; // the strip's own ends and a margin
        bool wrap = room > 0 && width > room;
        _hint.AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        _hint.CustomMinimumSize = new Vector2(wrap ? room : 0, 0);
        _hint.Text = text;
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
        _micSeal.Visible = mic != MicState.Hidden;
        // Crossed out: push-to-talk, not sending. White: open mic listening. Gold: sending
        _micIcon.Texture = mic == MicState.Muted ? GameArt.MicOff : GameArt.Mic;
        _micIcon.Modulate = mic == MicState.Talking ? UiTheme.Gold : UiTheme.Cream;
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
        row.GrowHorizontal = GrowDirection.Both;
        row.OffsetTop = 24;
        AddChild(row);
        _hintChip = new PanelContainer { Visible = false };
        _hintChip.AddThemeStyleboxOverride("panel", UiTheme.Strip(8));
        row.AddChild(_hintChip);
        _hint = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _hint.AddThemeFontSizeOverride("font_size", HintSize);
        _hintChip.AddChild(_hint);
    }

    private void BuildCard()
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 6);
        column.SetAnchorsPreset(LayoutPreset.CenterBottom);
        column.GrowVertical = GrowDirection.Begin;
        column.GrowHorizontal = GrowDirection.Both;
        column.OffsetBottom = -14;
        AddChild(column);
        _card = column;

        _help = new Label { HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = UiTheme.Floating };
        _help.AddThemeFontSizeOverride("font_size", 15);
        column.AddChild(_help);

        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        card.AddThemeStyleboxOverride("panel", UiTheme.Frame("card", 20, 18, 15));
        column.AddChild(card);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        card.AddChild(row);

        var portrait = Seal(60);
        row.AddChild(portrait);
        _emblem = Fill(portrait, 9);

        var info = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        info.AddThemeConstantOverride("separation", 2);
        row.AddChild(info);
        var names = new HBoxContainer();
        names.AddThemeConstantOverride("separation", 8);
        info.AddChild(names);
        _name = new Label();
        _name.AddThemeFontOverride("font", UiTheme.Bold);
        _name.AddThemeFontSizeOverride("font_size", 23);
        names.AddChild(_name);
        _flower = new Label { ThemeTypeVariation = UiTheme.Hint, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        _flower.AddThemeFontSizeOverride("font_size", 15);
        names.AddChild(_flower);

        var energyRow = new HBoxContainer();
        energyRow.AddThemeConstantOverride("separation", 6);
        info.AddChild(energyRow);
        var wing = Icon(GameArt.Wing, 18);
        wing.Modulate = UiTheme.Ink;
        energyRow.AddChild(wing);
        _energy = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(190, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        // An ink trough with a rim, so every fairy's color reads on the paper
        var back = new StyleBoxFlat { BgColor = UiTheme.Ink };
        _energyFill = new StyleBoxFlat { BgColor = Colors.White, BorderColor = UiTheme.Ink };
        _energyFill.SetBorderWidthAll(2);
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
        _micSeal = Seal(46);
        row.AddChild(_micSeal);
        _micIcon = Fill(_micSeal, 10);
        _corner = new Label { ThemeTypeVariation = UiTheme.Floating };
        row.AddChild(_corner);
    }

    private void BuildNotice()
    {
        // As wide as the view, so the text wraps in the narrow split-screen quarters
        _noticeChip = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _noticeChip.AddThemeStyleboxOverride("panel", UiTheme.Frame("card", 20, 20, 14));
        _noticeChip.SetAnchorsPreset(LayoutPreset.TopWide);
        _noticeChip.OffsetLeft = 24; _noticeChip.OffsetRight = -24; _noticeChip.OffsetTop = 44;
        AddChild(_noticeChip);
        _notice = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _notice.AddThemeFontSizeOverride("font_size", 17);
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

    /// <summary>A round ink stamp for an icon.</summary>
    private static TextureRect Seal(int size) => Icon(GameArt.Ui("seal"), size);

    private static TextureRect Fill(Control parent, int margin)
    {
        var icon = Icon(null, 0);
        icon.SetAnchorsPreset(LayoutPreset.FullRect);
        icon.OffsetLeft = icon.OffsetTop = margin;
        icon.OffsetRight = icon.OffsetBottom = -margin;
        parent.AddChild(icon);
        return icon;
    }
}
