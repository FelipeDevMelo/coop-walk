using Godot;

namespace CoopWalk.UI;

/// <summary>
/// What the group has picked up in this level, always at the top left while playing: coins and ancient seeds out of
/// all there are, and the sprout while it is carried home. A pickup makes its icon jump and lights its number.
/// One for the whole screen, as everything found belongs to the group.
/// </summary>
public partial class CollectedTally : CanvasLayer
{
    public Game Game { get; set; }

    private const float IconSize = 34;
    private const float RestAlpha = 0.9f;
    private const double PopSeconds = 0.7, LitSeconds = 2.5;

    /// <summary>One icon with its number.</summary>
    private sealed class Item
    {
        public HBoxContainer Row;
        public TextureRect Icon;
        public Label Count;
        public int Shown = -1; // -1: nothing shown yet, so what a level begins with is no pickup
        public Tween Tween;
    }

    private Item _coins, _seeds, _sprout;
    private Level _level;

    public override void _Ready()
    {
        Layer = 5;
        Visible = false;
        var row = new HBoxContainer { Theme = UiTheme.Shared, Position = new Vector2(16, 6), MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 18);
        AddChild(row);
        _coins = Add(row, GameArt.Coin);
        _seeds = Add(row, GameArt.Seed);
        _sprout = Add(row, GameArt.Sprout);
    }

    private static Item Add(Node parent, Texture2D icon)
    {
        var item = new Item
        {
            Row = new HBoxContainer { Modulate = new Color(1, 1, 1, RestAlpha), MouseFilter = Control.MouseFilterEnum.Ignore },
            Icon = new TextureRect
            {
                Texture = icon,
                CustomMinimumSize = new Vector2(IconSize, IconSize),
                PivotOffset = new Vector2(IconSize, IconSize) / 2,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            },
            Count = new Label { ThemeTypeVariation = UiTheme.Floating },
        };
        item.Row.AddThemeConstantOverride("separation", 6);
        item.Count.AddThemeFontOverride("font", UiTheme.Bold);
        item.Count.AddThemeFontSizeOverride("font_size", 21);
        parent.AddChild(item.Row);
        item.Row.AddChild(item.Icon);
        item.Row.AddChild(item.Count);
        return item;
    }

    public override void _Process(double delta)
    {
        var levels = Game.Levels;
        Visible = levels.Current != null && !Game.Menu.IsOpen && !Game.LobbyPlayers.IsOpen;
        if (levels.Current == null) return;
        if (levels.Current != _level)
        {
            _level = levels.Current;
            _coins.Shown = _seeds.Shown = _sprout.Shown = -1;
        }
        Show(_coins, levels.Chests(relics: false));
        Show(_seeds, levels.Chests(relics: true));
        bool sprout = levels.CarriesSprout;
        Show(_sprout, (sprout ? 1 : 0, sprout ? 1 : 0));
        _sprout.Count.Visible = false; // there is only one
    }

    private void Show(Item item, (int Found, int Total) now)
    {
        item.Row.Visible = now.Total > 0;
        if (item.Shown == now.Found) return;
        bool more = item.Shown >= 0 && now.Found > item.Shown;
        item.Shown = now.Found;
        item.Count.Text = $"{now.Found}/{now.Total}";
        if (more) Pop(item);
    }

    private void Pop(Item item)
    {
        GD.Print($"Tally: {item.Count.Text}");
        item.Tween?.Kill();
        item.Row.Modulate = Colors.White;
        item.Icon.Scale = Vector2.One * 2f;
        item.Count.AddThemeColorOverride("font_color", UiTheme.Gold);
        item.Tween = CreateTween();
        item.Tween.TweenProperty(item.Icon, "scale", Vector2.One, PopSeconds).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
        item.Tween.TweenInterval(LitSeconds);
        item.Tween.TweenCallback(Callable.From(() => item.Count.RemoveThemeColorOverride("font_color")));
        item.Tween.TweenProperty(item.Row, "modulate:a", RestAlpha, 0.5);
    }
}
