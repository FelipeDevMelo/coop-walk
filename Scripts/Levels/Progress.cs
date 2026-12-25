using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Levels;

/// <summary>
/// The group's saved game, one file on the host's machine: every <see cref="IKept"/> of the level that is done, and the
/// checkpoint. It is written by itself, moments after anything changes. Friends who join get it from the
/// host like any other state, so nothing is saved on their side. Only levels that ask for it are saved
/// (<see cref="Level.KeepsProgress"/>); puzzles left halfway start again.
/// </summary>
public partial class Progress : Node
{
    private const int Version = 1;
    private const string Header = "saved_game", Done = "done";
    private const double CheckSeconds = 0.5;

    /// <summary>Where it is saved, or empty to neither load nor save (tests and command-line sessions).</summary>
    public static string Path { get; set; } = "user://progress.cfg";

    public Game Game { get; set; }

    /// <summary>The next session begins from nothing. The saved game is only replaced once there is new progress.</summary>
    public bool StartOver { get; set; }

    private readonly Dictionary<string, IKept> _kept = new();
    private Dictionary<string, int> _saved = new();
    private int _savedCheckpoint;
    private bool _replaces; // the file holds another game, to set aside before the first save
    private double _timer;

    /// <summary>Whether there is a saved game to continue.</summary>
    public static bool Exists => Read() != null;

    /// <summary>Host, as a level loads: brings back what was done. Returns the checkpoint reached (0: none).</summary>
    public int Restore(Level level, IEnumerable<Node> nodes)
    {
        _kept.Clear();
        _saved = new();
        _savedCheckpoint = 0;
        if (Path == "" || !level.KeepsProgress) return 0;
        foreach (var node in nodes)
            if (node is IKept kept) _kept[level.GetPathTo(node)] = kept;

        var file = StartOver ? null : Read();
        StartOver = false;
        _replaces = file == null && FileAccess.FileExists(Path);
        if (file == null) return 0;
        // Parts the level no longer has are left out
        foreach (var key in file.HasSection(Done) ? file.GetSectionKeys(Done) : System.Array.Empty<string>())
            if (_kept.TryGetValue(key, out var kept)) kept.Kept = file.GetValue(Done, key).AsInt32();
        _saved = Snapshot();
        _savedCheckpoint = file.GetValue(Header, "checkpoint", 0).AsInt32();
        GD.Print($"Saved game loaded: {_saved.Count} things done, checkpoint {_savedCheckpoint}");
        return _savedCheckpoint;
    }

    public override void _Process(double delta)
    {
        if (_kept.Count == 0 || !Game.IsActiveHost || (_timer += delta) < CheckSeconds) return;
        _timer = 0;
        SaveIfChanged();
    }

    private void SaveIfChanged()
    {
        var now = Snapshot();
        int checkpoint = Game.Levels.RespawnOrder;
        if (checkpoint == _savedCheckpoint && now.Count == _saved.Count && now.All(d => _saved.GetValueOrDefault(d.Key) == d.Value)) return;
        // Remembered even if writing fails, so a full disk is not tried again twice a second
        (_saved, _savedCheckpoint) = (now, checkpoint);

        var file = new ConfigFile();
        file.SetValue(Header, "version", Version);
        file.SetValue(Header, "checkpoint", checkpoint);
        foreach (var (key, value) in now) file.SetValue(Done, key, value);
        // Written aside first: closing the game or losing power halfway leaves the previous save whole
        string aside = Path + ".new";
        var error = file.Save(aside);
        if (error == Error.Ok && _replaces) DirAccess.RenameAbsolute(Path, Path + ".old");
        if (error == Error.Ok) error = DirAccess.RenameAbsolute(aside, Path);
        if (error == Error.Ok) _replaces = false;
        else GD.Print($"Could not save the game: {error}");
    }

    private Dictionary<string, int> Snapshot() =>
        _kept.Where(k => k.Value.Kept != 0).ToDictionary(k => k.Key, k => k.Value.Kept);

    /// <summary>The saved game, or null when there is none this build can read.</summary>
    private static ConfigFile Read()
    {
        var file = new ConfigFile();
        if (Path == "" || !FileAccess.FileExists(Path) || file.Load(Path) != Error.Ok) return null;
        return file.GetValue(Header, "version", 0).AsInt32() == Version ? file : null;
    }
}
