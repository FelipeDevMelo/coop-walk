using Godot;

namespace CoopWalk.UI;

/// <summary>
/// Placeholder main menu and session status: level and fairy pickers, split-screen, Steam and
/// LAN buttons, a status line and a banner for big messages. Buttons call the session manager.
/// </summary>
public partial class MainMenu : Node
{
    public Game Game { get; set; }

    public bool IsOpen => _menu.Visible;
    public FairyType ChosenFairy => (FairyType)_fairyPicker.Selected;
    public string ChosenLevelId => LevelManager.Catalog[_levelPicker.Selected].Id;

    private Control _menu;
    private Label _status;
    private Label _banner;
    private Label _steamStatus;
    private Label _updateStatus;
    private Button _updateButton;
    private LineEdit _address;
    private OptionButton _fairyPicker;
    private OptionButton _levelPicker;
    private OptionButton _splitPicker;
    private Tween _bannerTween;

    public override void _Ready() => Build();

    public override void _Process(double delta)
    {
        var updater = Game.Updater;
        _updateStatus.Text = updater.State == Updater.UpdateState.Downloading
            ? $"{updater.Message} {updater.Progress:P0}"
            : updater.Message;
        _updateButton.Visible = updater.State == Updater.UpdateState.Available;
    }

    public void SetStatus(string text) => _status.Text = text;
    public void SetSteamStatus(string text) => _steamStatus.Text = text;

    public void SelectFairy(FairyType fairy) => _fairyPicker.Select((int)fairy);

    public bool SelectLevel(string id)
    {
        int index = System.Array.FindIndex(LevelManager.Catalog, l => l.Id == id);
        if (index >= 0) _levelPicker.Select(index);
        return index >= 0;
    }

    public void Open()
    {
        _menu.Visible = true;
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

    private void Build()
    {
        var layer = new CanvasLayer();
        AddChild(layer);

        _status = new Label { Position = new Vector2(12, 8) };
        layer.AddChild(_status);

        _banner = new Label { HorizontalAlignment = HorizontalAlignment.Center, Modulate = new Color(1, 1, 1, 0) };
        _banner.AddThemeFontSizeOverride("font_size", 36);
        _banner.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _banner.OffsetLeft = -500; _banner.OffsetRight = 500;
        _banner.OffsetTop = 80; _banner.OffsetBottom = 130;
        layer.AddChild(_banner);

        _menu = new VBoxContainer { Position = new Vector2(12, 40) };
        layer.AddChild(_menu);

        _menu.AddChild(new Label { Text = "Level (host):" });
        _levelPicker = new OptionButton();
        foreach (var (_, name) in LevelManager.Catalog) _levelPicker.AddItem(name);
        _menu.AddChild(_levelPicker);

        _menu.AddChild(new Label { Text = "Starting fairy:" });
        _fairyPicker = new OptionButton();
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var stats = FairyCatalog.Get((FairyType)i);
            _fairyPicker.AddItem($"{stats.DisplayName} ({stats.Flower})", i);
        }
        _menu.AddChild(_fairyPicker);

        // Local split-screen (offline, one device per player)
        _menu.AddChild(new HSeparator());
        var splitRow = new HBoxContainer();
        _splitPicker = new OptionButton();
        for (int n = 2; n <= Game.MaxPlayers; n++) _splitPicker.AddItem($"{n} players");
        splitRow.AddChild(_splitPicker);
        AddButton(splitRow, "Play local split-screen", () => Game.Session.StartSplitScreen(_splitPicker.Selected + 2));
        _menu.AddChild(splitRow);
        _menu.AddChild(new Label
        {
            Text = $"Gamepads connected: {Input.GetConnectedJoypads().Count} (player 1 uses keyboard + mouse if there are not enough)",
        });

        // Online over Steam (friends-only lobby, invites, no port forwarding)
        _menu.AddChild(new HSeparator());
        _steamStatus = new Label();
        _menu.AddChild(_steamStatus);
        AddButton(_menu, "Host on Steam (friends)", () => Game.Session.HostSteam());

        // Local network / direct IP (ENet)
        _menu.AddChild(new HSeparator());
        AddButton(_menu, "Host on LAN / IP", () => Game.Session.HostLan());
        _menu.AddChild(new Label { Text = "IP address or Steam lobby ID:" });
        _address = new LineEdit { Text = "127.0.0.1", CustomMinimumSize = new Vector2(260, 0) };
        _menu.AddChild(_address);
        AddButton(_menu, "Join by IP", () => Game.Session.JoinLan(_address.Text.Trim()));
        AddButton(_menu, "Join Steam lobby ID", () => Game.Session.JoinSteamLobby(_address.Text));

        // Build version, self-update and problem reports (F9 works anywhere in the game)
        _menu.AddChild(new HSeparator());
        _updateStatus = new Label();
        _menu.AddChild(_updateStatus);
        _updateButton = new Button { Text = "Update and restart" };
        _updateButton.Pressed += () => Game.Updater.Install();
        _menu.AddChild(_updateButton);
        AddButton(_menu, "Send report (logs), or press F9", () => Game.Reports.SendReport());

        _status.Text = "WASD / left stick: move. Mouse / right stick: camera. Space / A: jump, again in the air and hold to fly. " +
                       "LMB / RT: flower magic (hold). F / X: grab (hold). E / Y: swap to the fairy you aim at. Q / LB: next free fairy. " +
                       "C / B: aimed bot follows or waits. Z / D-pad up: all bots follow. V / D-pad down: all bots wait. Esc: free mouse.";
    }

    private static void AddButton(Node parent, string text, System.Action onPressed)
    {
        var button = new Button { Text = text };
        button.Pressed += onPressed;
        parent.AddChild(button);
    }
}
