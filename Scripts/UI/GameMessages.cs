using Godot;

namespace CoopWalk.UI;

/// <summary>
/// Text over the running game that belongs to no single player: the status line, the pause hint and the
/// ribbon with big messages. The status shows while connecting and with
/// the pause menu, the pause hint only at the start (the ribbon is above every menu: it also tells of lost connections and sent reports).
/// </summary>
public partial class GameMessages : Node
{
    private Label _status;
    private Label _pauseHint;
    private Control _ribbon;
    private Label _banner;
    private Tween _tween;
    private float _left;

    private const float Seconds = 8f;
    private const float FadePerSecond = 1.5f;

    /// <summary>
    /// Called every frame: whether the game is on screen, whether its level is there (while connecting it is
    /// not, and the status line is all there is to see) and whether the pause menu covers it.
    /// </summary>
    public void Update(bool playing, bool loaded, bool paused, float delta)
    {
        if (!playing) _left = Seconds; // counts from the moment the game appears
        else if (!paused) _left -= delta;
        float alpha = _left > 0 ? 1f : Mathf.MoveToward(_pauseHint.Modulate.A, 0f, FadePerSecond * delta);
        _pauseHint.Modulate = new Color(1, 1, 1, alpha);
        _pauseHint.Visible = playing && loaded && !paused;
        _status.Visible = paused || !loaded;
    }

    public override void _Ready()
    {
        var hud = new CanvasLayer { Layer = 5 };
        AddChild(hud);
        _status = new Label { Position = new Vector2(16, 12), Theme = UiTheme.Shared, ThemeTypeVariation = UiTheme.Floating };
        hud.AddChild(_status);

        _pauseHint = new Label { Text = "Esc / Start: pause and controls", Theme = UiTheme.Shared, ThemeTypeVariation = UiTheme.Floating };
        _pauseHint.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _pauseHint.GrowHorizontal = Control.GrowDirection.Begin;
        _pauseHint.OffsetLeft = -16; _pauseHint.OffsetRight = -16; _pauseHint.OffsetTop = 12;
        hud.AddChild(_pauseHint);

        var top = new CanvasLayer { Layer = 20 };
        AddChild(top);
        // As wide as the screen, so the ribbon stays centered whatever its text
        var row = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Theme = UiTheme.Shared,
        };
        row.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        row.OffsetTop = 40;
        top.AddChild(row);
        _ribbon = new PanelContainer { Modulate = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore };
        _ribbon.AddThemeStyleboxOverride("panel", UiTheme.Strip(9));
        row.AddChild(_ribbon);
        _banner = new Label();
        _banner.AddThemeFontOverride("font", UiTheme.Bold);
        _banner.AddThemeFontSizeOverride("font_size", 22);
        _banner.AddThemeColorOverride("font_color", UiTheme.Cream);
        _ribbon.AddChild(_banner);
    }

    public void SetStatus(string text) => _status.Text = text;

    /// <summary>Drops the message at once (a menu opened where it is).</summary>
    public void HideBanner()
    {
        _tween?.Kill();
        _ribbon.Modulate = Colors.Transparent;
    }

    public void ShowBanner(string text)
    {
        _banner.Text = text;
        _ribbon.Modulate = Colors.White;
        _tween?.Kill();
        _tween = CreateTween();
        _tween.TweenInterval(3.0);
        _tween.TweenProperty(_ribbon, "modulate:a", 0f, 1.5);
    }
}
