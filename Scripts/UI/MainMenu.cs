using Godot;
using System.Collections.Generic;

namespace CoopWalk.UI;

/// <summary>
/// The title screen (local co-op, host, join, controls, quit), plus the in-game status line and the
/// banner for big messages. Each way to play has its own page with only the choices it needs;
/// the level choice is shared between pages. Fairies are chosen in the hub, by swapping. Buttons only call the session manager.
/// Works with mouse, keyboard or gamepad: the first button of each page takes focus, Esc / B goes back.
/// </summary>
public partial class MainMenu : Node
{
    public Game Game { get; set; }

    public bool IsOpen => _menu.Visible;
    /// <summary>The fairy to ask for when a session starts; only the --fairy test option changes it.</summary>
    public FairyType ChosenFairy { get; private set; }
    public string ChosenLevelId => LevelCatalog.All[_level].Id;

    private int _level;
    private readonly List<OptionButton> _levelPickers = new();
    private readonly List<ProgressPicker> _progressPickers = new();

    private Control _menu;
    private PageStack _pages;
    private TitleScreen _title;
    private Control _classic;
    private VBoxContainer _column;
    private ScrollContainer _scroll;
    private VBoxContainer _bottom;
    private HSeparator _footerLine;
    private Label _notice;
    private Label _status;
    private Label _pauseHint;
    private Label _banner;
    private Label _steamStatus;
    private Label _updateStatus;
    private Button _updateButton;
    private Button _steamHost;
    private Button _steamJoin;
    private LineEdit _address;
    private OptionButton _splitPicker;
    private Tween _bannerTween;

    public override void _Ready()
    {
        // Keeps the pause hint and banner right while split-screen pauses the tree
        ProcessMode = ProcessModeEnum.Always;
        Build();
    }

    public override void _Process(double delta)
    {
        var updater = Game.Updater;
        _updateStatus.Text = updater.State == Updater.UpdateState.Downloading
            ? $"{updater.Message} {updater.Progress:P0}"
            : updater.Message;
        _updateButton.Visible = updater.State == Updater.UpdateState.Available;
        _notice.Visible = _notice.Text != "";
        _pauseHint.Visible = !IsOpen && !Game.Pause.IsOpen;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsOpen && @event.IsActionPressed("ui_cancel") && _pages.Back())
            GetViewport().SetInputAsHandled();
    }

    /// <summary>The status line: shown on the title screen (errors, connection) and at the top-left in game.</summary>
    public void SetStatus(string text)
    {
        _status.Text = text;
        _notice.Text = text;
    }

    public void SetSteamStatus(string text)
    {
        _steamStatus.Text = text;
        _steamHost.Disabled = _steamJoin.Disabled = !SteamService.IsReady;
    }

    public void SelectFairy(FairyType fairy) => ChosenFairy = fairy;

    public bool SelectLevel(string id)
    {
        int index = LevelCatalog.IndexOf(id);
        if (index >= 0) SetLevel(index);
        return index >= 0;
    }

    public void Open()
    {
        _menu.Visible = true;
        _pages.OpenHome();
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    public void Close(bool captureMouse)
    {
        _menu.Visible = false;
        if (captureMouse) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    /// <summary>A big message at the top of the screen that fades out.</summary>
    public void ShowBanner(string text)
    {
        _banner.Text = text;
        _banner.Modulate = Colors.White;
        _bannerTween?.Kill();
        _bannerTween = CreateTween();
        _bannerTween.TweenInterval(3.0);
        _bannerTween.TweenProperty(_banner, "modulate:a", 0f, 1.5);
    }

    // ---------------------------------------------------------------- layout

    private void Build()
    {
        var theme = UiTheme.Shared;
        BuildHud(theme);

        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        _menu = new Control { Theme = theme };
        _menu.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_menu);
        _menu.AddChild(UiTheme.Backdrop(1f));
        _title = new TitleScreen();
        _menu.AddChild(_title);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", side == "left" ? 96 : 48);
        _menu.AddChild(margin);
        _classic = margin;

        var column = _column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);
        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", 20);
        column.AddChild(titleRow);
        titleRow.AddChild(new TextureRect
        {
            Texture = GameArt.Icon,
            CustomMinimumSize = new Vector2(96, 96),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        });
        UiTheme.AddLabel(titleRow, "CoopWalk", UiTheme.Title, wrap: false).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        UiTheme.AddLabel(column, "Four flower fairies, one dying forest. A co-op adventure for 2 to 4 players.", UiTheme.Hint);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 16) });

        _pages = new PageStack { CustomMinimumSize = new Vector2(640, 0), SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        // Long pages (voice settings, controls) scroll instead of pushing the footer off screen
        var scroll = _scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true,
        };
        scroll.AddChild(_pages);
        column.AddChild(scroll);
        BuildHome();
        BuildLocal();
        BuildHost();
        BuildJoin();
        BuildControls();
        BuildSettings();

        _bottom = new VBoxContainer();
        column.AddChild(_bottom);
        _notice = UiTheme.AddLabel(_bottom, "");
        _notice.AddThemeColorOverride("font_color", UiTheme.GoldLight);
        _notice.CustomMinimumSize = new Vector2(520, 0);
        _notice.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        _bottom.AddChild(_footerLine = new HSeparator());
        BuildFooter(_bottom);

        _pages.PageChanged += ShowPageStyle;
        _pages.OpenHome();
    }

    /// <summary>
    /// The home page sits on the title art; the other pages need more room and use the plain layout.
    /// The buttons and footer are the same nodes in both, only moved.
    /// </summary>
    private void ShowPageStyle()
    {
        bool home = _pages.Current == "home";
        foreach (var picker in _progressPickers) picker.Refresh();
        _title.Visible = home;
        _footerLine.Visible = !home; // the title screen's dock already separates the footer
        _classic.Visible = !home;
        _pages.CustomMinimumSize = new Vector2(home ? 0 : 640, 0);
        _pages.SizeFlagsHorizontal = home ? Control.SizeFlags.ExpandFill : Control.SizeFlags.ShrinkBegin;
        Move(_scroll, home ? _title.Slot : _column);
        Move(_bottom, home ? _title.Dock : _column);
        if (home) _scroll.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private static void Move(Control node, Node parent)
    {
        if (node.GetParent() != parent) node.Reparent(parent, keepGlobalTransform: false);
    }

    private void BuildHome()
    {
        var page = _pages.AddPage("home");
        page.AddThemeConstantOverride("separation", 2);
        page.AddChild(new RejoinButton { Game = Game });
        UiTheme.AddButton(page, "Local co-op", () => _pages.Open("local"), UiTheme.Primary);
        UiTheme.AddButton(page, "Host online game", () => _pages.Open("host"));
        UiTheme.AddButton(page, "Join online game", () => _pages.Open("join"));
        UiTheme.AddButton(page, "Controls", () => _pages.Open("controls"));
        UiTheme.AddButton(page, "Settings", () => _pages.Open("settings"));
        UiTheme.AddButton(page, "Quit", () => Game.Session.QuitGame());
        // Flush left, like the lines of a printed booklet
        foreach (var child in page.GetChildren())
            if (child is Button button) button.Alignment = HorizontalAlignment.Left;
    }

    private void BuildLocal()
    {
        var page = _pages.AddPage("local");
        UiTheme.AddLabel(page, "Local co-op", UiTheme.Header);
        UiTheme.AddLabel(page, "Split-screen on this PC, one gamepad (or keyboard + mouse) per player.", UiTheme.Hint);
        _splitPicker = UiTheme.AddRow(page, "Players", new OptionButton());
        for (int n = 2; n <= Game.MaxPlayers; n++) _splitPicker.AddItem(Loc.T("{0} players", n));
        AddLevelPicker(page);
        page.AddChild(new DevicePicker { Plan = Game.Locals.DevicePlan, PlayerCount = () => _splitPicker.Selected + 2 });
        PageButtons(page, "Start", () => Game.Session.StartSplitScreen(_splitPicker.Selected + 2));
    }

    private void BuildHost()
    {
        var page = _pages.AddPage("host");
        UiTheme.AddLabel(page, "Host online game", UiTheme.Header);
        AddLevelPicker(page);
        _steamHost = UiTheme.AddButton(page, "Host on Steam (friends only)", () => Game.Session.HostSteam(), UiTheme.Primary);
        UiTheme.AddLabel(page, "Then press F2 / Back in game to invite friends. No port forwarding needed.", UiTheme.Hint);
        UiTheme.AddButton(page, "Host on LAN / direct IP", () => Game.Session.HostLan());
        UiTheme.AddLabel(page, Loc.T("Friends join with your IP address. Over the internet, forward port {0}.", SessionManager.Port), UiTheme.Hint);
        PageButtons(page, null, null);
    }

    private void BuildJoin()
    {
        var page = _pages.AddPage("join");
        UiTheme.AddLabel(page, "Join online game", UiTheme.Header);
        UiTheme.AddLabel(page, "Accepting a Steam invite joins automatically. Otherwise, type the host's address:", UiTheme.Hint);
        _address = UiTheme.AddRow(page, "Address", new LineEdit
        {
            Text = "127.0.0.1",
            PlaceholderText = "IP address or Steam lobby ID",
            SelectAllOnFocus = true,
        });
        _address.TextSubmitted += _ => Game.Session.JoinLan(_address.Text.Trim());
        UiTheme.AddButton(page, "Join by IP", () => Game.Session.JoinLan(_address.Text.Trim()), UiTheme.Primary);
        _steamJoin = UiTheme.AddButton(page, "Join Steam lobby ID", () => Game.Session.JoinSteamLobby(_address.Text));
        PageButtons(page, null, null);
    }

    private void BuildControls()
    {
        var page = _pages.AddPage("controls");
        UiTheme.AddLabel(page, "Controls", UiTheme.Header);
        page.AddChild(ControlsTable.Build());
        PageButtons(page, null, null);
    }

    private void BuildSettings()
    {
        var page = _pages.AddPage("settings");
        UiTheme.AddLabel(page, "Settings", UiTheme.Header);
        page.AddChild(new SettingsPanel { Game = Game });
        PageButtons(page, null, null);
    }

    /// <summary>The bottom of a page: an optional main action, then Back.</summary>
    private void PageButtons(Node page, string action, System.Action onAction)
    {
        page.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        if (action != null) UiTheme.AddButton(page, action, onAction, UiTheme.Primary);
        UiTheme.AddButton(page, "Back", () => _pages.Back());
    }

    private void BuildFooter(Node column)
    {
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 16);
        column.AddChild(footer);
        _updateStatus = UiTheme.AddLabel(footer, "", UiTheme.Hint, wrap: false);
        _updateButton = new Button { Text = "Update and restart", ThemeTypeVariation = UiTheme.Primary };
        _updateButton.Pressed += () => Game.Updater.Install();
        footer.AddChild(_updateButton);
        // Takes the space that is left and wraps, so long translations never push the report button off
        _steamStatus = UiTheme.AddLabel(footer, "", UiTheme.Hint);
        _steamStatus.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _steamStatus.HorizontalAlignment = HorizontalAlignment.Right;
        var report = new Button { Text = "Report a problem (F9)" };
        report.Pressed += () => Game.ReportForm.Open();
        footer.AddChild(report);
    }

    /// <summary>In-game text: the status line, the pause hint and the banner (above every menu).</summary>
    private void BuildHud(Theme theme)
    {
        var hud = new CanvasLayer { Layer = 5 };
        AddChild(hud);
        _status = new Label { Position = new Vector2(16, 12), Theme = theme, ThemeTypeVariation = UiTheme.Hint };
        _status.AddThemeColorOverride("font_outline_color", UiTheme.Night);
        _status.AddThemeConstantOverride("outline_size", 6);
        hud.AddChild(_status);

        _pauseHint = new Label { Text = "Esc / Start: pause and controls", Theme = theme, ThemeTypeVariation = UiTheme.Hint };
        _pauseHint.AddThemeColorOverride("font_outline_color", UiTheme.Night);
        _pauseHint.AddThemeConstantOverride("outline_size", 6);
        _pauseHint.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _pauseHint.GrowHorizontal = Control.GrowDirection.Begin;
        _pauseHint.OffsetLeft = -16; _pauseHint.OffsetRight = -16; _pauseHint.OffsetTop = 12;
        hud.AddChild(_pauseHint);

        var top = new CanvasLayer { Layer = 20 };
        AddChild(top);
        _banner = new Label { HorizontalAlignment = HorizontalAlignment.Center, Modulate = new Color(1, 1, 1, 0), Theme = theme };
        _banner.AddThemeFontSizeOverride("font_size", 36);
        _banner.AddThemeColorOverride("font_outline_color", UiTheme.Night);
        _banner.AddThemeConstantOverride("outline_size", 10);
        _banner.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _banner.OffsetLeft = -600; _banner.OffsetRight = 600;
        _banner.OffsetTop = 80; _banner.OffsetBottom = 130;
        top.AddChild(_banner);
    }

    // ---------------------------------------------------------------- shared choices

    private void AddLevelPicker(Node page)
    {
        var picker = UiTheme.AddRow(page, "Level", new OptionButton());
        foreach (var level in LevelCatalog.All) picker.AddItem(level.Name);
        picker.Select(_level);
        picker.ItemSelected += index => SetLevel((int)index);
        _levelPickers.Add(picker);
        var progress = new ProgressPicker { Game = Game, LevelId = () => ChosenLevelId };
        page.AddChild(progress);
        _progressPickers.Add(progress);
    }

    private void SetLevel(int index)
    {
        _level = index;
        foreach (var picker in _levelPickers) picker.Select(index);
        foreach (var picker in _progressPickers) picker.Refresh();
    }
}
