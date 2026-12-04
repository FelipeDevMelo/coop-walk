using Godot;

namespace CoopWalk.UI;

/// <summary>
/// The problem report form (F9 or "Report a problem"): a screenshot taken as it opens, a text field
/// for what happened, then Send or Cancel. While it is open this machine's players are idle, local
/// split-screen pauses, and closing it puts everything back the way it was.
/// </summary>
public partial class ReportDialog : Node
{
    /// <summary>Keeps the text well inside a Discord message (2000 characters).</summary>
    private const int MaxCharacters = 1500;
    private const int MaxScreenshotWidth = 1920;

    public Game Game { get; set; }

    public bool IsOpen => _root.Visible;

    private Control _root;
    private TextureRect _preview;
    private TextEdit _description;
    private Button _send;
    private byte[] _screenshot;
    private bool _opening;

    private bool _wasPaused;
    private bool _wasSuspended;
    private Input.MouseModeEnum _mouseMode;
    private Control _focus;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Build();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F9 }) Open();
    }

    /// <summary>Before the menus see it: Esc / Start / B close only this form.</summary>
    public override void _Input(InputEvent @event)
    {
        if (!IsOpen) return;
        if (@event.IsActionPressed("ui_cancel") || @event.IsActionPressed(InputSetup.Pause)) Close();
        // The text field keeps the d-pad for its cursor, so a gamepad needs a way out of it
        else if (@event is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.DpadDown } && _description.HasFocus())
            _send.GrabFocus();
        else return;
        GetViewport().SetInputAsHandled();
    }

    public async void Open()
    {
        if (IsOpen || _opening || Game.Reports.IsBusy) return;
        _opening = true;
        _screenshot = null;
        _preview.Texture = null;

        // Headless test runs draw nothing, so there is no picture to take
        if (DisplayServer.GetName() != "headless")
        {
            // The picture should show the game, not the pause menu the report was opened from
            Game.Pause.SetCovered(true);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            TakeScreenshot();
            Game.Pause.SetCovered(false);
        }
        _preview.Visible = _screenshot != null;

        _wasPaused = GetTree().Paused;
        _wasSuspended = PlayerInput.Suspended;
        _mouseMode = Input.MouseMode;
        _focus = GetViewport().GuiGetFocusOwner();

        if (Game.SplitScreen) GetTree().Paused = true;
        PlayerInput.Suspended = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _description.Text = "";
        _root.Visible = true;
        _description.GrabFocus();
        _opening = false;
        GD.Print("Report form opened");
    }

    private void Close()
    {
        _root.Visible = false;
        GetTree().Paused = _wasPaused;
        PlayerInput.Suspended = _wasSuspended;
        Input.MouseMode = _mouseMode;
        if (IsInstanceValid(_focus) && _focus.IsVisibleInTree()) _focus.GrabFocus();
    }

    private void Send()
    {
        Close();
        Game.Reports.SendReport(_description.Text.Trim(), _screenshot);
    }

    private void TakeScreenshot()
    {
        var image = GetViewport().GetTexture().GetImage();
        if (image == null) return;
        if (image.GetWidth() > MaxScreenshotWidth)
            image.Resize(MaxScreenshotWidth, image.GetHeight() * MaxScreenshotWidth / image.GetWidth(), Image.Interpolation.Bilinear);
        _screenshot = image.SavePngToBuffer();
        _preview.Texture = ImageTexture.CreateFromImage(image);
    }

    private void Build()
    {
        // Above the menus (10, 15), below the banner (20)
        var layer = new CanvasLayer { Layer = 17 };
        AddChild(layer);
        _root = new Control { Theme = UiTheme.Shared, Visible = false };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_root);
        _root.AddChild(UiTheme.Backdrop(0.85f));

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var card = new PanelContainer();
        center.AddChild(card);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) };
        column.AddThemeConstantOverride("separation", 8);
        card.AddChild(column);

        UiTheme.AddLabel(column, "Report a problem", UiTheme.Header);
        _preview = new TextureRect
        {
            CustomMinimumSize = new Vector2(0, 220),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        column.AddChild(_preview);
        _description = new TextEdit
        {
            PlaceholderText = "What happened? What were you doing?",
            CustomMinimumSize = new Vector2(0, 140),
            WrapMode = TextEdit.LineWrappingMode.Boundary,
        };
        _description.TextChanged += LimitLength;
        column.AddChild(_description);
        UiTheme.AddLabel(column, "Your text, this screenshot and the game logs go to the developer.", UiTheme.Hint);
        _send = UiTheme.AddButton(column, "Send report", Send, UiTheme.Primary);
        UiTheme.AddButton(column, "Cancel", Close);
    }

    private void LimitLength()
    {
        if (_description.Text.Length <= MaxCharacters) return;
        _description.Text = _description.Text[..MaxCharacters];
        _description.SetCaretLine(_description.GetLineCount() - 1);
        _description.SetCaretColumn(_description.GetLine(_description.GetLineCount() - 1).Length);
    }
}
