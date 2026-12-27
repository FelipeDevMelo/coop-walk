using Godot;

namespace CoopWalk.Camera;

/// <summary>What the HUD microphone icon shows.</summary>
public enum MicState { Hidden, Muted, Open, Talking }

/// <summary>
/// One player's on-screen HUD, kept out of the way: the crosshair, a line of help at the bottom, the fairy's emblem
/// in the bottom-left corner and the microphone in the bottom-right one. The rest shows
/// only while it matters and then fades: her name after a swap, flight energy while it is not full, hints when
/// they change. It only displays what <see cref="CameraRig"/> gives it.
/// </summary>
public partial class PlayerHud : Control
{
    private const float LowEnergy = 0.2f;
    private const int HintSize = 15;
    private const float BadgeWidth = 200; // the emblem with her name and energy
    private const float MicWidth = 58;
    private const float NarrowWidth = 700;
    private const float RestAlpha = 0.7f;
    private const float FadePerSecond = 2.5f;
    // How long each text stays before it fades
    private const float NameSeconds = 4f;
    private const float EnergySeconds = 1.2f; // after flight is full again
    private const float HintSeconds = 5f;
    private const float CornerSeconds = 10f;

    private TextureRect _crosshair;
    private PanelContainer _noticeChip;
    private Label _notice;
    private Label _hint;
    private TextureRect _emblem;
    private Control _info;
    private Label _name;
    private string _hintText = "";
    private ProgressBar _energy;
    private StyleBoxFlat _energyFill;
    private TextureRect _micIcon;
    private Control _micSeal;
    private Label _corner;
    private Color _fairyColor = Colors.White;
    private float _infoLeft, _hintLeft, _cornerLeft;
    private bool _hintStays;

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

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Fade(_info, ref _infoLeft, dt);
        Fade(_corner, ref _cornerLeft, dt);
        if (_hintStays) _hintLeft = HintSeconds;
        Fade(_hint, ref _hintLeft, dt);
    }

    /// <summary>Shows at once while there is time left, then fades away.</summary>
    private static void Fade(Control control, ref float left, float dt)
    {
        left -= dt;
        float alpha = left > 0 ? 1f : Mathf.MoveToward(control.Modulate.A, 0f, FadePerSecond * dt);
        control.Modulate = new Color(1, 1, 1, alpha);
    }

    public void SetFairy(FairyType type, FairyStats stats)
    {
        _fairyColor = stats.Color;
        _emblem.Texture = GameArt.Emblem(type);
        _name.Text = stats.DisplayName;
        _infoLeft = NameSeconds;
    }

    public void SetEnergy(float value, float max)
    {
        _energy.MaxValue = max;
        _energy.Value = value;
        if (value < max * 0.995f) _infoLeft = Mathf.Max(_infoLeft, EnergySeconds);
        // Warn before flight cuts out
        _energyFill.BgColor = value < max * LowEnergy ? UiTheme.Red.Lightened(0.15f) : _fairyColor;
    }

    /// <summary>
    /// The line at the bottom. A swap target is shown in gold and tints the crosshair. It fades after a while
    /// unless it <paramref name="stays"/>.
    /// </summary>
    public void SetHint(string text, bool swapTarget, bool stays = false)
    {
        text = (text ?? "").Replace("   |   ", "  \u00b7  ");
        if (text != _hintText) _hintLeft = HintSeconds;
        _hint.Text = _hintText = text;
        _hintStays = swapTarget || stays;
        _hint.AddThemeColorOverride("font_color", swapTarget ? UiTheme.Gold : UiTheme.Cream);
        _crosshair.Modulate = swapTarget ? UiTheme.Gold : Colors.White;
    }

    /// <summary>The crosshair stays faint until there is something to aim at.</summary>
    public void SetAiming(bool aiming) => _crosshair.SelfModulate = new Color(1, 1, 1, aiming ? 1f : 0.25f);

    /// <summary>A message at the top of this view (a missing device). Empty hides it.</summary>
    public void SetNotice(string text)
    {
        _notice.Text = text;
        _noticeChip.Visible = !string.IsNullOrEmpty(text);
    }

    /// <summary>The microphone icon (bottom right) and a line of text at the top left (split-screen player).</summary>
    public void SetCorner(string text, MicState mic)
    {
        if (_corner.Text != text) _cornerLeft = CornerSeconds;
        _corner.Text = text;
        if (_micSeal.Visible != (mic != MicState.Hidden))
        {
            _micSeal.Visible = mic != MicState.Hidden;
            FitHint(); // narrow views have no room for both on the same spot
        }
        // Crossed out: push-to-talk, not sending. White: open mic listening. Gold: sending
        _micIcon.Texture = mic == MicState.Muted ? GameArt.MicOff : GameArt.Mic;
        _micIcon.Modulate = mic == MicState.Talking ? UiTheme.Gold : UiTheme.Cream;
        _micSeal.Modulate = new Color(1, 1, 1, mic == MicState.Muted ? 0.45f : mic == MicState.Open ? RestAlpha : 1f);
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

        // At the bottom beside the fairy's emblem, so it never covers the fairies
        _hint = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = UiTheme.Floating,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _hint.AddThemeFontSizeOverride("font_size", HintSize);
        _hint.SetAnchorsPreset(LayoutPreset.BottomWide);
        _hint.GrowVertical = GrowDirection.Begin;
        _hint.OffsetLeft = BadgeWidth;
        _hint.OffsetTop = _hint.OffsetBottom = -14;
        Resized += FitHint;
        FitHint();
        AddChild(_hint);
    }

    /// <summary>Centered on the view; in split-screen quarters it takes all the room beside the emblem.</summary>
    private void FitHint()
    {
        bool narrow = Size.X < NarrowWidth;
        _hint.OffsetRight = !narrow ? -BadgeWidth : _micSeal is { Visible: true } ? -MicWidth : -14;
        _hint.HorizontalAlignment = narrow ? HorizontalAlignment.Right : HorizontalAlignment.Center;
    }

    private void BuildCard()
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        row.SetAnchorsPreset(LayoutPreset.BottomLeft);
        row.GrowVertical = GrowDirection.Begin;
        row.OffsetLeft = 14; row.OffsetBottom = -14;
        AddChild(row);

        var portrait = Seal(44);
        portrait.Modulate = new Color(1, 1, 1, RestAlpha);
        row.AddChild(portrait);
        _emblem = Fill(portrait, 7);

        var info = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        info.AddThemeConstantOverride("separation", 2);
        row.AddChild(info);
        _info = info;
        _name = new Label { ThemeTypeVariation = UiTheme.Floating };
        _name.AddThemeFontOverride("font", UiTheme.Bold);
        info.AddChild(_name);

        _energy = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(120, 9) };
        // An ink trough with a rim, so every fairy's color reads on any scene
        var back = new StyleBoxFlat { BgColor = new Color(UiTheme.Ink, 0.8f) };
        _energyFill = new StyleBoxFlat { BgColor = Colors.White, BorderColor = UiTheme.Ink };
        _energyFill.SetBorderWidthAll(2);
        _energy.AddThemeStyleboxOverride("background", back);
        _energy.AddThemeStyleboxOverride("fill", _energyFill);
        info.AddChild(_energy);
    }

    private void BuildCorner()
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        row.SetAnchorsPreset(LayoutPreset.BottomRight);
        row.GrowVertical = GrowDirection.Begin;
        row.GrowHorizontal = GrowDirection.Begin;
        row.OffsetLeft = row.OffsetRight = -14; row.OffsetBottom = -14;
        AddChild(row);
        _micSeal = Seal(34);
        row.AddChild(_micSeal);
        _micIcon = Fill(_micSeal, 8);
        _corner = new Label { ThemeTypeVariation = UiTheme.Floating, Position = new Vector2(14, 12) };
        AddChild(_corner);
    }

    private void BuildNotice()
    {
        // As wide as the view, so the text wraps in the narrow split-screen quarters
        _noticeChip = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _noticeChip.AddThemeStyleboxOverride("panel", UiTheme.Strip(8));
        _noticeChip.SetAnchorsPreset(LayoutPreset.TopWide);
        _noticeChip.OffsetLeft = 24; _noticeChip.OffsetRight = -24; _noticeChip.OffsetTop = 44;
        AddChild(_noticeChip);
        _notice = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _notice.AddThemeFontSizeOverride("font_size", 15);
        _notice.AddThemeColorOverride("font_color", UiTheme.Cream);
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
