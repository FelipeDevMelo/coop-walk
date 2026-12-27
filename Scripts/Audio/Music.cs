using Godot;

namespace CoopWalk.Audio;

/// <summary>
/// Background music: the menu theme while the main menu or the lobby is open, the lighter hub theme while a local
/// player is in the hub, a bright one from the moment the land around a player heals, silence elsewhere. Changes cross-fade, and a theme that faded out restarts
/// from the top. Follows the game volume (everything plays on the master bus).
/// </summary>
public partial class Music : Node
{
    private const float FadeSeconds = 1.5f;

    private sealed class Track
    {
        public string Name;
        public AudioStreamPlayer Player;
        public float Volume; // linear, at full fade
        public float Fade;   // 0..1
    }

    public Game Game { get; set; }

    private Track _menu;
    private Track _hub;
    private Track _healed;
    private const float EdgeMargin = 6f; // how far out of the healed land its music still plays on
    private Track _current;
    // Headless test runs have nobody listening, and a sound still playing at quit is logged as an error
    private readonly bool _silent = DisplayServer.GetName() == "headless";

    public override void _Ready()
    {
        // Keeps playing and fading while split-screen pauses the tree
        ProcessMode = ProcessModeEnum.Always;
        _menu = Add("menu", -4f);
        _hub = Add("hub", -6f);
        _healed = Add("healed", -9f);
    }

    public override void _Process(double delta)
    {
        var wanted = Game.Menu.IsOpen || Game.LobbyPlayers.IsOpen ? _menu : InHub() ? _hub : InHealedLand() ? _healed : null;
        if (wanted != _current)
        {
            _current = wanted;
            GD.Print($"Music: {wanted?.Name ?? "off"}");
        }
        Step(_menu, (float)delta);
        Step(_hub, (float)delta);
        Step(_healed, (float)delta);
    }

    private bool InHub() => AnyLocal((level, at) => level.IsInHub(at));
    private bool InHealedLand() => AnyLocal((level, at) => level.IsAlive(at, _current == _healed ? EdgeMargin : 0));

    // Split-screen shares the speakers: one player there is enough
    private bool AnyLocal(System.Func<Level, Vector3, bool> there)
    {
        var level = Game.Levels.Current;
        if (level == null) return false;
        foreach (var slot in Game.Locals.Slots)
            if (slot.Rig.Target is { } fairy && there(level, fairy.GlobalPosition)) return true;
        return false;
    }

    private Track Add(string name, float volumeDb)
    {
        var stream = GD.Load<AudioStreamOggVorbis>($"res://Assets/Music/{name}.ogg");
        stream.Loop = true;
        var player = new AudioStreamPlayer { Name = name, Stream = stream };
        AddChild(player);
        return new Track { Name = name, Player = player, Volume = Mathf.DbToLinear(volumeDb) };
    }

    private void Step(Track track, float delta)
    {
        track.Fade = Mathf.MoveToward(track.Fade, track == _current ? 1f : 0f, delta / FadeSeconds);
        if (track.Fade <= 0f)
        {
            if (track.Player.Playing) track.Player.Stop();
            return;
        }
        track.Player.VolumeDb = Mathf.LinearToDb(track.Fade * track.Volume);
        if (!_silent && !track.Player.Playing) track.Player.Play();
    }
}
