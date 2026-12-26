using Godot;
using System.Collections.Generic;

namespace CoopWalk.UI;

/// <summary>
/// The title screen (local co-op, host, join, controls, quit). It also passes status lines and banners on to
/// <see cref="GameMessages"/>. Each way to play has its own page with only the choices it needs;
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

    /// <summary>How many players share this screen in the next online game.</summary>
    public int OnlinePlayers { get; private set; } = LostSession.Players;

    private int _level;
    private readonly List<OptionButton> _onlinePlayerPickers = new();
    private readonly List<OptionButton> _levelPickers = new();
    private readonly List<ProgressPicker> _progressPickers = new();

    private Control _menu;
    private PageStack _pages;
    private TitleScreen _title;
    private ScrollContainer _scroll;
    private GameMessages _messages;
    private Label _notice;
    private Label _steamStatus;
    private Label _updateStatus;
    private Button _updateButton;
    private Button _steamHost;
    private Button _steamJoin;
    private LineEdit _address;
    private OptionButton _splitPicker;

    public override void _Ready()
    {
        // The banner and the update progress go on while split-screen pauses the tree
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
        _messages.Update(playing: !IsOpen, loaded: Game.Levels.Current != null, Game.Pause.IsOpen, (float)delta);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsOpen && @event.IsActionPressed("ui_cancel") && _pages.Back())
            GetViewport().SetInputAsHandled();
    }

    /// <summary>The status line: shown on the title screen (errors, connection) and at the top-left in game.</summary>
    public void SetStatus(string text)
    {
        _messages.SetStatus(text);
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
    public void ShowBanner(string text) => _messages.ShowBanner(text);
    public void HideBanner() => _messages.HideBanner();

    // ---------------------------------------------------------------- layout

    private void Build()
    {
        _messages = new GameMessages();
        AddChild(_messages);

        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        _menu = new Control { Theme = UiTheme.Shared };
        _menu.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_menu);
        _title = new TitleScreen();
        _menu.AddChild(_title);

        _pages = new PageStack { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        // Long pages (voice settings, controls) scroll instead of pushing the footer off screen
        var scroll = _scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true,
        };
        // Keeps the controls clear of the scroll bar
        var gutter = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        gutter.AddThemeConstantOverride("margin_right", 14);
        gutter.AddChild(_pages);
        scroll.AddChild(gutter);
        _title.Slot.AddChild(scroll);
        BuildHome();
        BuildLocal();
        BuildHost();
        BuildJoin();
        BuildControls();
        BuildSettings();

        var bottom = new VBoxContainer();
        _title.Dock.AddChild(bottom);
        _notice = UiTheme.AddLabel(bottom, "");
        _notice.AddThemeColorOverride("font_color", UiTheme.Gold);
        BuildFooter(bottom);

        _pages.PageChanged += ShowPageStyle;
        _pages.OpenHome();
    }

    /// <summary>
    /// The home page is printed on the title art; the other pages need more room and get their own sheet
    /// over it. The pages are the same nodes in both, only moved.
    /// </summary>
    private void ShowPageStyle()
    {
        bool home = _pages.Current == "home";
        foreach (var picker in _progressPickers) picker.Refresh();
        Control parent = home ? _title.Slot : _title.PageSheet;
        _title.PageSheet.Visible = !home;
        if (_scroll.GetParent() != parent) _scroll.Reparent(parent, keepGlobalTransform: false);
        if (home) _scroll.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private void BuildHome()
    {
        var page = _pages.AddPage("home");
        page.AddThemeConstantOverride("separation", 2);
        page.AddChild(new RejoinButton { Game = Game });
        UiTheme.AddButton(page, "Local co-op", () => _pages.Open("local"));
        UiTheme.AddButton(page, "Host online game", () => _pages.Open("host"));
        UiTheme.AddButton(page, "Join online game", () => _pages.Open("join"));
        UiTheme.AddButton(page, "Controls", () => _pages.Open("controls"));
        UiTheme.AddButton(page, "Settings", () => _pages.Open("settings"));
        UiTheme.AddButton(page, "Quit", () => Game.Session.QuitGame());
    }

    private void BuildLocal()
    {
        var page = _pages.AddPage("local");
        UiTheme.AddLabel(page, "Local co-op", UiTheme.Header);
        UiTheme.AddLabel(page, "Split-screen on this PC, one gamepad (or keyboard + mouse) per player.", UiTheme.Hint);
        _splitPicker = UiRows.AddRow(page, "Players", new OptionButton());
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
        AddOnlinePlayersPicker(page);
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
        _address = UiRows.AddRow(page, "Address", new LineEdit
        {
            Text = "127.0.0.1",
            PlaceholderText = "IP address or Steam lobby ID",
            SelectAllOnFocus = true,
        });
        AddOnlinePlayersPicker(page);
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
        _updateStatus = UiTheme.AddLabel(footer, "", UiTheme.HintOnInk, wrap: false);
        _updateButton = new Button { Text = "Update and restart", ThemeTypeVariation = UiTheme.OpenTab };
        _updateButton.Pressed += () => Game.Updater.Install();
        footer.AddChild(_updateButton);
        // Takes the space that is left and wraps, so long translations never push the report button off
        _steamStatus = UiTheme.AddLabel(footer, "", UiTheme.HintOnInk);
        _steamStatus.MaxLinesVisible = 2; // a loader error can be a page long; the log has all of it
        _steamStatus.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _steamStatus.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _steamStatus.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _steamStatus.HorizontalAlignment = HorizontalAlignment.Right;
        var report = new Button { Text = "Report a problem (F9)", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        report.Pressed += () => Game.ReportForm.Open();
        footer.AddChild(report);
    }

    // ---------------------------------------------------------------- shared choices

    private void AddLevelPicker(Node page)
    {
        var picker = UiRows.AddRow(page, "Level", new OptionButton());
        foreach (var level in LevelCatalog.All) picker.AddItem(level.Name);
        picker.Select(_level);
        picker.ItemSelected += index => SetLevel((int)index);
        _levelPickers.Add(picker);
        var progress = new ProgressPicker { Game = Game, LevelId = () => ChosenLevelId };
        page.AddChild(progress);
        _progressPickers.Add(progress);
    }

    /// <summary>Online, friends can share this screen too; their devices show once there is more than one player.</summary>
    private void AddOnlinePlayersPicker(Node page)
    {
        var picker = UiRows.AddRow(page, "Players on this PC", new OptionButton());
        picker.AddItem("1 player");
        for (int n = 2; n <= Game.MaxPlayers; n++) picker.AddItem(Loc.T("{0} players", n));
        picker.Select(OnlinePlayers - 1);
        picker.ItemSelected += index => SetOnlinePlayers((int)index + 1);
        _onlinePlayerPickers.Add(picker);
        page.AddChild(new DevicePicker { Plan = Game.Locals.DevicePlan, PlayerCount = () => OnlinePlayers, HideWhenAlone = true });
    }

    public void SetOnlinePlayers(int players)
    {
        OnlinePlayers = Mathf.Clamp(players, 1, Game.MaxPlayers);
        foreach (var picker in _onlinePlayerPickers) picker.Select(OnlinePlayers - 1);
    }

    private void SetLevel(int index)
    {
        _level = index;
        foreach (var picker in _levelPickers) picker.Select(index);
        foreach (var picker in _progressPickers) picker.Refresh();
    }
}
