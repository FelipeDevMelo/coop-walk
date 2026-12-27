using Godot;

namespace CoopWalk.UI;

/// <summary>
/// The game's 2D art (files under Assets/, imported by Godot), loaded once and shared by the
/// menus and every player's HUD. The fairy emblems follow the order of <see cref="FairyType"/>.
/// </summary>
public static class GameArt
{
    private static readonly string[] EmblemFiles = { "heavy", "small", "swift", "lantern" };
    private static readonly Texture2D[] Emblems = new Texture2D[EmblemFiles.Length];

    public static Texture2D Icon => Load(ref _icon, "res://Assets/Icon/icon.svg");
    public static Texture2D Title => Load(ref _title, "res://Assets/Title/title.png");
    public static Texture2D TitleSelector => Load(ref _selector, "res://Assets/Title/selector.png");
    public static Texture2D Crosshair => Load(ref _crosshair, "res://Assets/Hud/crosshair.svg");
    public static Texture2D Wing => Load(ref _wing, "res://Assets/Hud/wing.svg");
    public static Texture2D Mic => Load(ref _mic, "res://Assets/Hud/mic.svg");
    public static Texture2D MicOff => Load(ref _micOff, "res://Assets/Hud/mic_off.svg");

    /// <summary>What the group picks up, for its count on screen.</summary>
    public static Texture2D Coin => Load(ref _coin, "res://Assets/Hud/coin.svg");
    public static Texture2D Seed => Load(ref _seed, "res://Assets/Hud/seed.svg");
    public static Texture2D Sprout => Load(ref _sprout, "res://Assets/Hud/sprout.svg");

    /// <summary>A piece of the interface kit (Assets/Ui). Not cached here: the theme keeps what it uses.</summary>
    public static Texture2D Ui(string name) => GD.Load<Texture2D>($"res://Assets/Ui/{name}.svg");

    private static Texture2D _icon, _title, _selector, _crosshair, _wing, _mic, _micOff, _coin, _seed, _sprout;

    public static Texture2D Emblem(FairyType fairy) =>
        Load(ref Emblems[(int)fairy], $"res://Assets/Fairies/{EmblemFiles[(int)fairy]}.svg");

    private static Texture2D Load(ref Texture2D cache, string path) => cache ??= GD.Load<Texture2D>(path);
}
