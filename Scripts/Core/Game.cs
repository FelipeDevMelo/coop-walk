using Godot;
using System.Linq;

namespace CoopWalk.Core;

/// <summary>
/// Composition root of the game (the "Main" scene). It only creates the systems, holds the
/// session-wide state they share, and runs the per-frame host simulation in a fixed order.
///
/// Systems are child nodes with fixed names, because RPCs are addressed by node path and the
/// path must be identical on every peer. All four fairies always exist; each is controlled by a
/// player or by a bot simulated by the host. The host runs the world and replicates it.
/// </summary>
public partial class Game : Node3D
{
    public const int MaxPlayers = 4;

    /// <summary>True on the host (also in offline split-screen).</summary>
    public bool IsServer { get; set; }

    /// <summary>This instance's peer id (1 for the host), or 0 before any session starts.</summary>
    public long LocalPeer { get; set; }

    /// <summary>
    /// A session with no network: everyone plays at this machine, so it can really pause and needs no
    /// voice chat. Whether the screen is split is another matter (<see cref="LocalPlayers.IsSplit"/>).
    /// </summary>
    public bool Offline { get; set; }

    public VideoOptions Video { get; private set; }
    public BotNavigation Navigation { get; private set; }
    public FairyRoster Roster { get; private set; }
    public PlayerNames Names { get; private set; }
    public MagicSystem Magic { get; private set; }
    public CarrySystem Carry { get; private set; }
    public StrengthSystem Strength { get; private set; }
    public BotDirector Bots { get; private set; }
    public Progress Progress { get; private set; }
    public LevelManager Levels { get; private set; }
    public VoiceChat Voice { get; private set; }
    public LocalPlayers Locals { get; private set; }
    public CouchPlayers Couch { get; private set; }
    public Lobby Lobby { get; private set; }
    public LobbyPlayers LobbyPlayers { get; private set; }
    public MainMenu Menu { get; private set; }
    public Music Music { get; private set; }
    public Sfx Sfx { get; private set; }
    public PauseMenu Pause { get; private set; }
    public ReportService Reports { get; private set; }
    public ReportDialog ReportForm { get; private set; }
    public Updater Updater { get; private set; }
    public SessionManager Session { get; private set; }

    /// <summary>Host-only simulation runs only while hosting with a live multiplayer peer.</summary>
    public bool IsActiveHost =>
        IsServer && Multiplayer.MultiplayerPeer is { } peer &&
        peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected;

    public override void _Ready()
    {
        Bindings.Load();
        InputSetup.Register();
        GameSettings.Load();
        GameSettings.ApplyVolume();
        Loc.Apply();
        VideoSettings.Load();

        // Creation order matters: each system may use the ones created before it in its _Ready.
        Video = Add(new VideoOptions { Name = "Video" });
        Navigation = Add(new BotNavigation { Name = "BotNav" });
        Roster = Add(new FairyRoster { Name = "Roster", Game = this });
        Names = Add(new PlayerNames { Name = "Names", Game = this });
        Magic = Add(new MagicSystem { Name = "Magic", Game = this });
        Carry = Add(new CarrySystem { Name = "Carry", Game = this });
        Strength = Add(new StrengthSystem { Name = "Strength", Game = this });
        Bots = Add(new BotDirector { Name = "Bots", Game = this });
        Progress = Add(new Progress { Name = "Progress", Game = this });
        Levels = Add(new LevelManager { Name = "Levels", Game = this });
        Voice = Add(new VoiceChat
        {
            Name = "Voice",
            // In the lobby nobody has a place in the world yet: voices are heard flat
            FairyOfPeer = peer => LobbyPlayers.IsOpen ? null : Roster.FairyOf(peer),
            // No voice offline: everyone is in the same room
            CanTalk = () => !Offline && (Locals.Primary.Target != null || LobbyPlayers.IsOpen) &&
                            Multiplayer.MultiplayerPeer?.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected,
            IsTyping = () => ReportForm.IsOpen,
        });
        Locals = Add(new LocalPlayers { Name = "LocalPlayers", Game = this });
        Couch = Add(new CouchPlayers { Name = "Couch", Game = this });
        Lobby = Add(new Lobby { Name = "Lobby", Game = this });
        LobbyPlayers = Add(new LobbyPlayers { Name = "LobbyPlayers", Game = this });
        Updater = Add(new Updater { Name = "Updater" });
        Menu = Add(new MainMenu { Name = "Menu", Game = this });
        Pause = Add(new PauseMenu { Name = "Pause", Game = this });
        Music = Add(new Music { Name = "Music", Game = this });
        Sfx = Add(new Sfx { Name = "Sfx", Game = this });
        Reports = Add(new ReportService { Name = "Reports", Game = this });
        ReportForm = Add(new ReportDialog { Name = "ReportForm", Game = this });
        Add(new MenuPointer { Name = "MenuPointer" });
        Add(new WindowLog { Name = "WindowLog" });
        Session = Add(new SessionManager { Name = "Session", Game = this });
        // Last: it may start a session from the command line, which needs everything above
#if DEBUG // the test shortcuts are left out of release builds (see CoopWalk.csproj)
        Add(new Debugging.DebugShortcuts { Name = "Debug", Game = this });
#endif
    }

    /// <summary>
    /// Finalizes dropped Godot wrappers (arrays, dictionaries) while the engine is still up. Left to
    /// the finalizer thread, one can run during shutdown and crash with an access violation.
    /// </summary>
    public override void _ExitTree()
    {
        System.GC.Collect();
        System.GC.WaitForPendingFinalizers();
    }

    private T Add<T>(T node) where T : Node
    {
        AddChild(node);
        return node;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Levels.Current == null) return;

        // Every peer tracks checkpoints itself, since each one respawns the fairies it simulates
        Levels.UpdateCheckpoints();

        if (!IsActiveHost) return;
        float dt = (float)delta;
        Roster.AssignFollowTargets();
        Bots.Think(dt);
        Magic.Simulate(dt);
        Carry.ReleaseOverstretchedGrabs();
        Strength.Simulate(dt);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Esc opens the pause menu (PauseMenu), which frees the mouse; clicking the game captures it again
        if (@event is InputEventMouseButton { Pressed: true } && !Menu.IsOpen && !Pause.IsOpen && !ReportForm.IsOpen)
            CaptureMouse();
    }

    /// <summary>Gives the mouse to the camera of whoever uses it. The lobby keeps it free: there it points at fairies.</summary>
    public void CaptureMouse()
    {
        if (!LobbyPlayers.IsOpen && Locals.Slots.Any(s => s.Controls.UsesMouse)) Input.MouseMode = Input.MouseModeEnum.Captured;
    }
}
