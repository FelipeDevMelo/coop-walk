using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Levels;

/// <summary>
/// Loads levels and runs their session-wide rules: checkpoints, respawn and the area's sprout.
/// The level is always a child named "Level", so node paths match on every peer, and its elements
/// are collected in tree order, which is also identical everywhere (list indexes are used in RPCs).
///
/// Joining: the host sends ClientLoadLevel first; the client loads, answers LevelReady (from then on
/// level objects replicate to it, see <see cref="Net.IsPeerReady"/>) and asks for a fairy.
/// </summary>
public partial class LevelManager : Node
{
    public Game Game { get; set; }

    public Level Current { get; private set; }
    public string CurrentId { get; private set; }

    private readonly List<Door> _doors = new();
    private readonly List<Checkpoint> _checkpoints = new();
    private readonly List<Sprout> _sprouts = new();
    private PlantingSpot _plantingSpot; // only the hub world has one
    private readonly List<TreasureChest> _chests = new();
    private readonly List<SeedBed> _beds = new(); // likewise
    private SpineFruit _fruit; // only in Level 1
    private readonly List<ClingSurface> _spiny = new();
    private int _respawnOrder;
    private bool _continues; // the host brought back a saved game

    /// <summary>The highest checkpoint reached (0: none yet).</summary>
    public int RespawnOrder => _respawnOrder;

    /// <summary>Whether Jaru can cling to spiny walls: from the start, except where a fruit must give it to her.</summary>
    public bool SpinesGrown => _fruit is null or { Eaten: true };
    private readonly HashSet<long> _readyPeers = new(); // host: peers that finished loading the level

    public override void _Ready()
    {
        Net.IsPeerReady = peer => peer == 1 || _readyPeers.Contains(peer);
    }

    /// <summary>Loads a level and hands its elements to the systems that use them.</summary>
    public void Load(string id)
    {
        if (Current != null)
        {
            Game.RemoveChild(Current);
            Current.QueueFree();
        }

        CurrentId = id;
        Current = LevelCatalog.Create(id);
        Current.Name = "Level";
        Level.ActiveFallLimit = Current.FallLimit;
        Game.AddChild(Current);
        Art.ToonWorld.Apply(Current); // the code-built scenery gets the world's cel shading

        var nodes = new List<Node>();
        CollectAll(Current, nodes);
        bool host = Game.IsServer;

        var objects = nodes.OfType<HeavyObject>().ToList();
        foreach (var simulated in nodes.OfType<IHostSimulated>()) simulated.Simulate = host;
        Game.Carry.SetObjects(objects);
        Game.Magic.SetTargets(nodes);

        Game.Strength.SetTargets(nodes.OfType<PullRope>(), nodes.OfType<IBreakable>());
        Game.Bots.OnLevelLoaded(Current);

        _doors.Clear();
        _doors.AddRange(nodes.OfType<Door>());
        _checkpoints.Clear();
        _checkpoints.AddRange(nodes.OfType<Checkpoint>());
        _sprouts.Clear();
        _sprouts.AddRange(nodes.OfType<Sprout>());
        foreach (var sprout in _sprouts) sprout.Collected += OnSproutCollected;

        _chests.Clear();
        _chests.AddRange(nodes.OfType<TreasureChest>());
        foreach (var chest in _chests) chest.OpenedNow += () => OnChestOpened(chest);

        _beds.Clear();
        _beds.AddRange(nodes.OfType<SeedBed>());
        foreach (var bed in _beds) bed.PlantedSeed += OnSeedPlanted;

        _spiny.Clear();
        _spiny.AddRange(nodes.OfType<ClingSurface>());
        _fruit = nodes.OfType<SpineFruit>().FirstOrDefault();
        if (_fruit != null)
        {
            _fruit.Roster = Game.Roster;
            _fruit.Advanced += OnFruitAdvanced;
        }
        GrowSpines();

        _plantingSpot = nodes.OfType<PlantingSpot>().FirstOrDefault();
        if (_plantingSpot != null) _plantingSpot.PlantedSprout += OnSproutPlanted;

        _respawnOrder = 0;
        Game.Roster.SetRespawnPoint(Current.SpawnPoint);
        bool continues = host && Resume(nodes);

        // Only the host simulates bots, so only the host needs the walkable map
        if (host) Game.Navigation.Bake(Current);
        GD.Print($"Loaded level {Current.DisplayName}: {objects.Count} objects, {_doors.Count} doors, {_checkpoints.Count} checkpoints");
        _continues = continues;
        Announce();
    }

    /// <summary>The ribbon with where the group is: as the level loads, and again when the lobby closes.</summary>
    public void Announce() => Game.Menu.ShowBanner(
        _continues ? "The forest remembers: you continue where the group stopped."
        : Current.Tagline == "" ? Current.DisplayName : $"{Loc.T(Current.DisplayName)}: {Loc.T(Current.Tagline)}");

    /// <summary>
    /// Host: brings the saved game back, if any, and puts the fairies where the group stopped: its last
    /// checkpoint, or the hub once the sprout is planted.
    /// </summary>
    private bool Resume(List<Node> nodes)
    {
        int order = Game.Progress.Restore(Current, nodes);
        var checkpoint = _checkpoints.FirstOrDefault(c => c.Order == order);
        if (checkpoint != null && _plantingSpot is not { Planted: true }) Reach(checkpoint);
        Game.Roster.PlaceAt(_respawnOrder > 0 ? checkpoint.GlobalPosition : Current.SpawnPoint);
        return order > 0 || nodes.Any(n => n is IKept { Kept: not 0 });
    }

    private static void CollectAll(Node node, List<Node> into)
    {
        into.Add(node);
        foreach (var child in node.GetChildren()) CollectAll(child, into);
    }

    private void OnSproutCollected()
    {
        if (_plantingSpot == null)
        {
            Game.Menu.ShowBanner(Loc.T("Sprout collected! The {0} blooms again.", Current.DisplayName));
            Current.Restore();
            return;
        }
        // The way back must stay open: gates would otherwise shut behind the group
        foreach (var door in _doors)
            if (!door.Secret) door.Latched = true;
        _plantingSpot.Await();
        Game.Menu.ShowBanner("Sprout collected! Take it back to the Mother Tree.");
    }

    private void OnFruitAdvanced(SpineFruit.Stages stage)
    {
        if (stage == SpineFruit.Stages.WithSmall) Game.Menu.ShowBanner("The fruit of the old mandacaru! Take it to Heavy.");
        if (stage != SpineFruit.Stages.Eaten) return;
        GrowSpines();
        Game.Menu.ShowBanner("Heavy's spines have grown: now she can cling to spiny walls!");
    }

    private void GrowSpines()
    {
        foreach (var wall in _spiny) wall.Slippery = !SpinesGrown;
    }

    private void OnChestOpened(TreasureChest chest)
    {
        var (found, total) = Chests(chest.Relic);
        string text = chest.Relic ? "An ancient seed and a piece of the old painting! {0}/{1} in this area" : "Found a coin! {0}/{1} in this area";
        if (chest.Relic && _beds.Count > 0) text = "An ancient seed and a piece of the old painting! {0}/{1}. Plant it at the Mother Tree.";
        Game.Menu.ShowBanner(Loc.T(text, found, total));
    }

    /// <summary>Chests of the level opened and in all: those with an ancient seed, or those with a coin.</summary>
    public (int Found, int Total) Chests(bool relics) =>
        (_chests.Count(c => c.Relic == relics && c.Opened), _chests.Count(c => c.Relic == relics));

    /// <summary>The group has the sprout and has not planted it yet.</summary>
    public bool CarriesSprout => _plantingSpot is { Planted: false } && _sprouts.Any(s => s.IsCollected);

    private void OnSeedPlanted() =>
        Game.Menu.ShowBanner(_beds.All(b => b.Planted)
            ? "The four seeds are awake, and the ground opens under the Mother Tree"
            : Loc.T("The ancient seed grows again! {0}/{1} at the Mother Tree", _beds.Count(b => b.Planted), _beds.Count));

    private void OnSproutPlanted()
    {
        Game.Menu.ShowBanner("The Mother Tree blooms again.");
        Current.Restore();
    }

    /// <summary>The highest-order checkpoint any fairy has reached becomes everyone's respawn point.</summary>
    public void UpdateCheckpoints()
    {
        foreach (var checkpoint in _checkpoints)
        {
            if (checkpoint.Order <= _respawnOrder || !checkpoint.Unlocked || !checkpoint.HasFairyInside) continue;
            Reach(checkpoint);
            Game.Menu.ShowBanner("Checkpoint reached");
        }
    }

    private void Reach(Checkpoint checkpoint)
    {
        checkpoint.Activate();
        _respawnOrder = checkpoint.Order;
        Game.Roster.SetRespawnPoint(checkpoint.GlobalPosition);
    }

    /// <summary>
    /// Host: tell a joining peer the group's checkpoint. It only sees where the fairies are now, so
    /// it cannot know about one they have already walked past.
    /// </summary>
    public void SendStateTo(long peer)
    {
        if (_respawnOrder > 0) RpcId(peer, nameof(SyncCheckpoint), _respawnOrder);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncCheckpoint(int order)
    {
        var checkpoint = _checkpoints.FirstOrDefault(c => c.Order == order);
        if (checkpoint == null || order <= _respawnOrder) return;
        GD.Print($"Checkpoint from the host: {checkpoint.Name}");
        Reach(checkpoint);
    }

    // ---------------------------------------------------------------- joining

    /// <summary>Host: tell a joining peer which level to load (sent before any other state).</summary>
    public void SendLevelTo(long peer) => RpcId(peer, nameof(ClientLoadLevel), CurrentId);

    /// <summary>
    /// Client: ask the host for the level and the session state once the connection is fully up.
    /// The host cannot push this on its own peer_connected signal: over Steam the host sees the peer
    /// before the client can receive, and the packets sent then are lost (client stuck on "Loading level").
    /// The request carries the client's build so the host can refuse a different version.
    /// </summary>
    public void AskForLevel() => RpcId(1, nameof(RequestJoinState), BuildInfo.Commit);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestJoinState(string clientBuild)
    {
        if (!Game.IsServer) return;
        var peer = Multiplayer.GetRemoteSenderId();

        // Two release builds must match exactly; dev builds (no version.txt) are let through
        if (BuildInfo.IsPackaged && clientBuild != "dev" && clientBuild != BuildInfo.Commit)
        {
            GD.Print($"Refused peer {peer}: build {clientBuild} does not match host build {BuildInfo.Commit}");
            RpcId(peer, nameof(ClientBuildMismatch), BuildInfo.Short);
            return;
        }

        if (Game.Lobby.Room <= 0)
        {
            Game.Roster.Refuse(peer);
            return;
        }

        // Same reliable channel and order as before: level first, then roster, then carry state.
        SendLevelTo(peer);
        Game.Names.SendStateTo(peer);
        Game.Roster.SendStateTo(peer);
        Game.Lobby.SendStateTo(peer);
        Game.Carry.SendStateTo(peer);
        Game.Strength.SendStateTo(peer);
        SendStateTo(peer);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ClientBuildMismatch(string hostBuild) => Game.Session.OnBuildMismatch(hostBuild);

    public void OnPeerLeft(long peer) => _readyPeers.Remove(peer);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ClientLoadLevel(string id)
    {
        Load(id);
        Game.Menu.SetStatus(Loc.T("Playing {0}", Current.DisplayName));
        RpcId(1, nameof(LevelReady));
        Game.Names.Announce(); // before the fairy, so her tag is right from the start
        if (Game.Lobby.Skip) Game.Roster.AskForFairy(0, (int)Game.Menu.ChosenFairy);
        else Game.LobbyPlayers.Open(Game.Menu.OnlinePlayers);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void LevelReady()
    {
        if (Game.IsServer) _readyPeers.Add(Multiplayer.GetRemoteSenderId());
    }
}
