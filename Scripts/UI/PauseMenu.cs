using Godot;

namespace CoopWalk.UI;

/// <summary>
/// In-game pause menu (Esc / Start): resume, controls, problem report, leave, quit. Leaving and
/// quitting ask for confirmation first. Offline it really pauses the game; online the world keeps
/// running for the others, so only the controls at this machine are suspended.
/// </summary>
public partial class PauseMenu : Node
{
    public Game Game { get; set; }

    public bool IsOpen => _root.Visible;

    private CanvasLayer _layer;
    private Control _root;
    private PageStack _pages;
    private Button _couchButton;
    private Label _subtitle;
    private Label _confirmText;
    private Button _confirmButton;
    private System.Action _confirmAction;

    public override void _Ready()
    {
        // Must keep handling input while the tree is paused (offline)
        ProcessMode = ProcessModeEnum.Always;
        Build();
    }

    public override void _ExitTree()
    {
        // Static and the scene reloads when leaving a session: never leave players frozen
        PlayerInput.Suspended = false;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Esc is both the pause action and ui_cancel; gamepad B is ui_cancel only (it orders bots in game)
        bool pause = @event.IsActionPressed(InputSetup.Pause);
        bool cancel = IsOpen && @event.IsActionPressed("ui_cancel");
        if (!pause && !cancel) return;

        if (IsOpen)
        {
            if (!_pages.Back()) Resume();
        }
        else if (!Game.Menu.IsOpen) Open();
        else return;
        GetViewport().SetInputAsHandled();
    }

    public void Open()
    {
        _root.Visible = true;
        Game.Menu.HideBanner();
        _subtitle.Text = Game.Offline
            ? "The game is paused."
            : "Online games keep running for the other players while this menu is open.";
        _couchButton.Visible = !Game.LobbyPlayers.IsOpen; // there friends come and go on the screen itself
        _pages.OpenHome();
        if (Game.Offline) GetTree().Paused = true;
        PlayerInput.Suspended = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Stops drawing the menu without closing it, so a screenshot shows the game behind.</summary>
    public void SetCovered(bool covered) => _layer.Visible = !covered;

    public void Resume()
    {
        _root.Visible = false;
        GetTree().Paused = false;
        PlayerInput.Suspended = false;
        Game.CaptureMouse();
    }

    private void Confirm(string text, string action, System.Action onConfirm)
    {
        _confirmText.Text = text;
        _confirmButton.Text = action;
        _confirmAction = onConfirm;
        _pages.Open("confirm");
    }

    private void AskToLeave(int seat) => Confirm(
        Loc.T("Player {0} stops playing? Their fairy stays as a bot, and they can come back at any time.", seat + 1),
        "Leave", () =>
        {
            Resume();
            Game.Couch.Leave(seat);
        });

    /// <summary>The table scrolls when the window is too short for it.</summary>
    private void BuildControlsTable(Node page)
    {
        const float around = 270; // the card's frame, its heading and the Back button
        var table = ControlsTable.Build();
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var gutter = new MarginContainer();
        gutter.AddThemeConstantOverride("margin_right", 20);
        gutter.AddChild(table);
        scroll.AddChild(gutter);
        page.AddChild(scroll);
        void Fit() => scroll.CustomMinimumSize = new Vector2(0,
            Mathf.Min(table.GetCombinedMinimumSize().Y, _root.Size.Y - around));
        table.MinimumSizeChanged += Fit;
        _root.Resized += Fit;
        Fit();
    }

    private void Build()
    {
        _layer = new CanvasLayer { Layer = 15 };
        AddChild(_layer);
        _root = new Control { Theme = UiTheme.Shared, Visible = false };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(_root);
        _root.AddChild(UiTheme.Backdrop(0.6f));

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var card = new PanelContainer();
        center.AddChild(card);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        card.AddChild(column);

        UiTheme.AddLabel(column, "Paused", UiTheme.Header);
        _subtitle = UiTheme.AddLabel(column, "", UiTheme.Hint);
        _subtitle.CustomMinimumSize = new Vector2(440, 0);
        column.AddChild(new HSeparator());
        _pages = new PageStack();
        column.AddChild(_pages);

        var home = _pages.AddPage("home");
        UiTheme.AddButton(home, "Resume", Resume);
        _couchButton = UiTheme.AddButton(home, "Players on this PC", () => _pages.Open("couch"));
        UiTheme.AddButton(home, "Controls", () => _pages.Open("controls"));
        UiTheme.AddButton(home, "Settings", () => _pages.Open("settings"));
        UiTheme.AddButton(home, "Report a problem", () => Game.ReportForm.Open());
        UiTheme.AddButton(home, "Leave to main menu", () => Confirm(
            Game.IsServer && !Game.Offline
                ? "Leave the game? You are the host: everyone else will be disconnected too."
                : "Leave the game and go back to the main menu?",
            "Leave", () => Game.Session.LeaveSession()));
        UiTheme.AddButton(home, "Quit to desktop", () => Confirm(
            Game.IsServer && !Game.Offline
                ? "Quit CoopWalk? You are the host: everyone else will be disconnected too."
                : "Quit CoopWalk?",
            "Quit", () => Game.Session.QuitGame()));

        var couch = _pages.AddPage("couch");
        couch.AddChild(new CouchPage { Game = Game, LeaveAsked = AskToLeave });
        UiTheme.AddButton(couch, "Back", () => _pages.Back());

        var controls = _pages.AddPage("controls");
        BuildControlsTable(controls);
        UiTheme.AddButton(controls, "Back", () => _pages.Back());

        var settings = _pages.AddPage("settings");
        settings.AddChild(new SettingsPanel { Game = Game, CustomMinimumSize = new Vector2(660, 0), ScrollHeight = 320 });
        UiTheme.AddButton(settings, "Back", () => _pages.Back());

        var confirm = _pages.AddPage("confirm");
        _confirmText = UiTheme.AddLabel(confirm, "");
        _confirmText.CustomMinimumSize = new Vector2(440, 0);
        // Cancel first, so the default focus is the safe choice
        UiTheme.AddButton(confirm, "Cancel", () => _pages.Back());
        _confirmButton = UiTheme.AddButton(confirm, "", () => _confirmAction?.Invoke(), UiTheme.DangerItem);
    }
}
