using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--progress-test" (forest, hosting): plays bits of Level 1, loads the forest again as a new session would, and
/// checks that all of it is back; then a damaged save, starting over, and a finished area. Uses its own file.
/// </summary>
public partial class ProgressTest : LevelOneTest
{
    protected override string Label => "Progress test";
    protected override bool CanStart => Game.Levels.CurrentId == "forest" && Game.Locals.Primary.Target != null;

    private const string File = "user://progress-test.cfg";
    private Vector3 Hub => Game.Levels.Current.SpawnPoint;
    private T In<T>(string path) where T : Node => Game.Levels.Current.GetNode<T>(path);

    protected override async Task Run()
    {
        Clean();
        Progress.Path = File;
        await Again();
        Report("without a save the group begins in the hub, with nothing done", !Progress.Exists && Done().Count == 0 && AtHub());
        var names = All(Game.Levels.Current).Where(n => n is IKept).Select(n => Game.Levels.Current.GetPathTo(n).ToString()).ToList();
        Report("everything that is saved has a name of its own", names.Count > 20 && !names.Any(n => n.Contains('@')));

        // As the group would by playing: the fruit to its last step, two detours, a seed, half of the trail
        In<SpineFruit>("Mandacaru/SpineFruit").Stage = SpineFruit.Stages.Fallen;
        In<TreasureChest>("Mandacaru/CaveChest").Kept = 1;
        In<TreasureChest>("Mandacaru/FallenChest").Kept = 1;
        In<SeedBed>("CaveSeedBed").Planted = true;
        In<SwingBridge>("Mandacaru/Bridge").Kept = 1;
        In<TurningStone>("RootStoneA").Kept = 2;
        In<Door>("RootWater").Latched = true;
        foreach (var door in new[] { "RootGate", "Mandacaru/CliffStair", "Mandacaru/FallenLid" }) In<Door>(door).Latched = true;
        Place(Me, In<Checkpoint>("Mandacaru/CheckpointCliff").GlobalPosition + Vector3.Up * 0.3f);
        await Wait(2);
        var before = Done();
        await Again();
        var after = Done();
        Report($"all {before.Count} come back", before.Count == 10 && Same(before, after));
        Report("the group is at its last checkpoint, on the ground", Game.Levels.RespawnOrder == 3 &&
            Game.Roster.All.All(f => f.IsOnFloor() && f.GlobalPosition.DistanceTo(In<Checkpoint>("Mandacaru/CheckpointCliff").GlobalPosition) < 6));
        Report("the seed not yet planted still waits for its bed", In<SeedBed>("FallenSeedBed").Waiting && !In<SeedBed>("CaveSeedBed").Waiting);
        // A real crossing: the bridge holds a fairy
        var bridge = In<SwingBridge>("Mandacaru/Bridge");
        var middle = bridge.GlobalPosition.Lerp(bridge.RestEnd, 0.5f);
        Place(Me, middle + Vector3.Up * 1.5f);
        await Wait(1.5);
        Report("the bridge is across and holds", Me.IsOnFloor() && Me.GlobalPosition.DistanceTo(middle) < 3);

        // The fruit reaches Jaru, who may now cling, also next time
        bool slippery = In<ClingSurface>("TreeSpines").Slippery;
        In<SpineFruit>("Mandacaru/SpineFruit").Stage = SpineFruit.Stages.WithSmall;
        Place(Game.Roster[FairyType.Small], Game.Roster[FairyType.Heavy].GlobalPosition + new Vector3(1, 0.1f, 0));
        await Wait(1.5);
        await Again();
        Report("Jaru's grown spines last", slippery && Game.Levels.SpinesGrown && !In<ClingSurface>("TreeSpines").Slippery);

        Game.Progress.StartOver = true;
        await Again();
        bool fresh = Done().Count == 0 && AtHub() && Progress.Exists;
        await Again();
        Report("starting over begins from nothing, and keeps the save until there is progress", fresh && Done().Count == 10);
        Game.Progress.StartOver = true;
        await Again();
        In<Sprout>("Mandacaru/Sprout").IsCollected = true;
        Place(Me, In<Checkpoint>("Mandacaru/CheckpointCave").GlobalPosition + Vector3.Up * 0.3f);
        await Wait(1.5);
        await Again();
        Report("the sprout still waits to be planted, with the way back open", In<Sprout>("Mandacaru/Sprout").IsCollected && !AtHub() && In<Door>("RootGate").Open);
        Place(Me, In<PlantingSpot>("PlantingSpot").GlobalPosition + Vector3.Up * 0.3f);
        await Wait(1.5);
        await Again();
        Report("a finished area begins in the hub, planted", In<PlantingSpot>("PlantingSpot").Planted && AtHub());
        Report("the game before starting over is set aside", FileAccess.FileExists(File + ".old"));

        using (var file = FileAccess.Open(File, FileAccess.ModeFlags.Write)) file.StoreString("[saved_game]\nversion=99\n");
        await Again();
        Report("a save this build cannot read is no save", !Progress.Exists && Done().Count == 0 && AtHub());

        Progress.Path = "";
        Clean();
        GetTree().Quit();
    }

    /// <summary>What a new session on this machine does.</summary>
    private async Task Again()
    {
        // A new session has the fairies nowhere in the level yet
        foreach (var fairy in Game.Roster.All) Place(fairy, Hub + Vector3.Up * 0.3f + Vector3.Right * (int)fairy.Fairy);
        await Wait(0.2);
        Game.Levels.Load("forest");
        await Wait(1.5);
        foreach (var fairy in Game.Roster.All) fairy.FollowTarget = null;
    }

    private bool AtHub() => Game.Levels.RespawnOrder == 0 && Game.Roster.All.All(f => f.GlobalPosition.DistanceTo(Hub) < 6);

    private Dictionary<string, int> Done() => All(Game.Levels.Current).Where(n => n is IKept { Kept: not 0 })
        .ToDictionary(n => Game.Levels.Current.GetPathTo(n).ToString(), n => ((IKept)n).Kept);

    private static bool Same(Dictionary<string, int> a, Dictionary<string, int> b) => a.Count == b.Count && a.All(p => b.GetValueOrDefault(p.Key) == p.Value);

    private static IEnumerable<Node> All(Node node) => node.GetChildren().SelectMany(All).Prepend(node);

    private static void Clean()
    {
        foreach (var end in new[] { "", ".new", ".old" })
            if (FileAccess.FileExists(File + end)) DirAccess.RemoveAbsolute(File + end);
    }
}
