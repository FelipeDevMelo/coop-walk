using Godot;

namespace CoopWalk.Bots;

/// <summary>What a bot is thinking, shown as a bubble over her head.</summary>
public enum BotMood
{
    None,
    Thinking, // looking around, considering
    Curious,  // noticed something she could try
    Idea,     // knows what to do (or was asked to)
    Happy,    // it worked
    Puzzled,  // it did not work, or she cannot get there
}

/// <summary>
/// The thought bubble over a bot fairy. The host's mind sets <see cref="Mood"/>; it replicates with
/// the fairy's state (<see cref="FairySync"/>), so every player sees it. Hidden while a player drives her.
/// </summary>
public partial class BotEmote : Sprite3D
{
    private static readonly string[] Files = { "", "thinking", "curious", "idea", "happy", "puzzled" };
    private static readonly Texture2D[] Textures = new Texture2D[Files.Length];

    private BotMood _mood;
    private float _pop;

    public BotMood Mood
    {
        get => _mood;
        set
        {
            if (_mood == value) return;
            _mood = value;
            _pop = 0;
            if (value != BotMood.None) Texture = TextureOf(value);
        }
    }

    public override void _Ready()
    {
        FixedSize = true;
        PixelSize = 0.001f;
        Offset = new Vector2(70, 150); // above and to the right of the name tag, in texture pixels
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        NoDepthTest = true;
        RenderPriority = 2;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        bool show = _mood != BotMood.None && GetParent<FairyCharacter>().IsBot;
        Visible = show;
        if (!show) return;
        // A small pop when a new thought appears
        _pop = Mathf.Min(1f, _pop + (float)delta * 6f);
        Scale = Vector3.One * (0.6f + 0.4f * Mathf.Sin(_pop * Mathf.Pi / 2) + (1f - _pop) * 0.3f * _pop);
    }

    private static Texture2D TextureOf(BotMood mood) =>
        Textures[(int)mood] ??= GD.Load<Texture2D>($"res://Assets/Hud/emote_{Files[(int)mood]}.svg");
}
