using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// The brain that knows the solution. It holds every affordance in the level and which door each
/// one opens, watches how long the group has been stuck at its current goal, and turns that into a
/// hint level: the bots' own minds (<see cref="BotMind"/>) only see what the hint level allows.
/// Progress (a door opening, a jar breaking, a plate pressed) resets the clock.
/// </summary>
public sealed class PuzzleOracle
{
    /// <summary>Seconds stuck before each hint level: look around, try nearby things, go for the right element, act directly.</summary>
    public static readonly float[] TierSeconds = { 0f, 15f, 45f, 90f };

    // A goal counts as "where the group is" within this distance of a player
    private const float GoalRange = 22f;
    // Helpers (seeds, branches, lights, spiny walls) this close to a goal's triggers belong to it
    private const float AboveRange = 8f;             // a branch and what it leads to are this close, seen from above
    private const float SupportRange = 14f;

    // Things farther under her feet than this are in another place: the hall under the hub, a cave under a hill
    private const float StoreyBelow = 5f;

    private readonly List<Affordance> _all = new();
    private readonly List<Door> _doors = new();
    private readonly List<Sprout> _sprouts = new();
    private readonly List<Node3D> _others = new(); // bridges to lock, chests to open
    private int _progress = -1;
    private Node3D _goal;

    public IReadOnlyList<Affordance> All => _all;

    /// <summary>Seconds since the last progress while the group stood at its current goal.</summary>
    public float Stuck { get; private set; }

    /// <summary>The nearest unsolved goal to the players (a closed door or an uncollected sprout), or null.</summary>
    public Node3D Goal => _goal;

    /// <summary>0: look around, 1: try nearby things, 2: go for the right element, 3: act directly.</summary>
    public int Tier
    {
        get
        {
            int tier = 0;
            while (tier + 1 < TierSeconds.Length && Stuck >= TierSeconds[tier + 1]) tier++;
            return tier;
        }
    }

    public void Load(Node level)
    {
        _all.Clear();
        _all.AddRange(AffordanceCatalog.Build(level));
        var nodes = level.FindChildren("*", "", true, false);
        _doors.Clear();
        _doors.AddRange(nodes.OfType<Door>().Where(d => d.Triggers.Count > 0 && (!d.Secret || _all.Any(a => a.Opens == d))));
        _sprouts.Clear();
        _sprouts.AddRange(nodes.OfType<Sprout>());
        _others.Clear();
        _others.AddRange(nodes.OfType<SwingBridge>().Cast<Node3D>().Concat(nodes.OfType<TreasureChest>()).Concat(nodes.OfType<SpineFruit>()));
        _progress = -1;
        _goal = null;
        Stuck = 0;
        GD.Print($"Bot oracle: {_all.Count} affordances, {_all.Count(a => a.Opens != null)} open a door");
    }

    /// <summary>Host, every physics frame: advance the stuck clock around the players' goal.</summary>
    public void Step(float dt, IReadOnlyList<FairyCharacter> players)
    {
        int progress = _doors.Count(Solved) + _sprouts.Count(s => s.IsCollected) + _others.Count(Solved) +
                       _all.Count(a => a.Opens != null && a.IsDone); // a decoy jar is not progress
        var goal = players.Count == 0 ? null : NearestGoal(players);
        // Only new progress counts: a plate pressed and let go again is not a step forward
        if (progress > _progress || goal != _goal)
        {
            if (_progress >= 0) GD.Print($"Bot oracle: {(goal != _goal ? "new goal" : "progress")}, hints reset");
            _progress = progress;
            _goal = goal;
            Stuck = 0;
        }
        if (goal != null && players.Any(p => p.GlobalPosition.DistanceTo(goal.GlobalPosition) < GoalRange)) Stuck += dt;
    }

    /// <summary>Whether a goal is reached: a door open, a bridge locked, a chest opened, a sprout collected.</summary>
    public static bool Solved(Node3D goal) => goal switch
    {
        Door door => door.Open,
        SwingBridge bridge => bridge.Locked,
        TreasureChest chest => chest.Opened,
        Sprout sprout => sprout.IsCollected,
        SpineFruit fruit => fruit.Eaten,
        _ => true,
    };

    private Node3D NearestGoal(IReadOnlyList<FairyCharacter> players)
    {
        var goals = _doors.Cast<Node3D>().Concat(_sprouts).Concat(_others).Where(g => !Solved(g) && !(g is Door d && d.GetNodeOrNull(d.After) is Door { Open: false }));
        return goals.OrderBy(g => players.Min(p => p.GlobalPosition.DistanceTo(g.GlobalPosition)))
            .FirstOrDefault(g => players.Any(p => p.GlobalPosition.DistanceTo(g.GlobalPosition) < GoalRange * 2));
    }

    /// <summary>What a fairy can do within a radius: everything, useful or not (the curious stage).</summary>
    public IEnumerable<Affordance> Near(Vector3 point, float radius, FairyType who) =>
        _all.Where(a => a.CanBeDoneBy(who) && a.Element.GlobalPosition.DistanceTo(point) < radius && a.Element.GlobalPosition.Y > point.Y - StoreyBelow);

    /// <summary>What actually helps with a goal: its triggers, and helpers near them.</summary>
    public IEnumerable<Affordance> RelevantTo(Node3D goal, FairyType who)
    {
        if (goal == null) return Enumerable.Empty<Affordance>();
        var anchors = _all.Where(a => a.Opens == goal).Select(a => a.Spot).Append(goal.GlobalPosition).ToList();
        return _all.Where(a => a.CanBeDoneBy(who) && !a.IsDone && (a.Opens == goal || (a.Opens == null && IsHelper(a) &&
            anchors.Any(p => p.DistanceTo(a.Element.GlobalPosition) < SupportRange))));
    }

    /// <summary>Elements that open nothing themselves but let the others get somewhere.</summary>
    private static bool IsHelper(Affordance a) =>
        a.Kind is AffordanceKind.Channel or AffordanceKind.Cling or AffordanceKind.Mount && a.Element is not LightClue and not LightChest;

    /// <summary>The unfinished affordance whose element is nearest to an aimed point (for the help prompt), or null.</summary>
    public Affordance At(Vector3 point, float radius) =>
        _all.Where(a => !a.IsDone && Distance(a, point) < radius).OrderBy(a => Distance(a, point)).FirstOrDefault();

    /// <summary>What a seed or a golden mark leads up to: the unfinished parts of a puzzle over it, nearest first.</summary>
    public IEnumerable<Affordance> Above(Affordance mark)
    {
        var from = mark.Element.GlobalPosition;
        return _all.Where(a => a.Opens != null && !a.IsDone && a.Element.GlobalPosition.Y > from.Y + 0.5f &&
                               new Vector2(a.Element.GlobalPosition.X - from.X, a.Element.GlobalPosition.Z - from.Z).Length() < AboveRange)
            .OrderBy(a => a.Element.GlobalPosition.DistanceTo(from));
    }

    /// <summary>
    /// Somewhere a flyer can land on the way up to a point too high to reach in one flight: a grown
    /// branch or seed, a revealed platform, a clinging Heavy's head. Null when there is none now.
    /// </summary>
    public Vector3? PerchToward(Vector3 from, Vector3 to, float reach, IEnumerable<FairyCharacter> fairies)
    {
        var perches = _all.Select(a => a.Element switch
            {
                GrowBranch { Solid: true } b => b.GlobalTransform * new Vector3(0, b.Size.Y / 2, b.Size.Z * 0.6f),
                GrowPlant p when p.Height > 1f => p.GlobalPosition + Vector3.Up * (p.Height + 0.1f),
                HiddenPlatform { Revealed: true } h => h.GlobalPosition + Vector3.Up * (h.Size.Y / 2),
                _ => (Vector3?)null,
            })
            .Concat(fairies.Where(f => f.Clinging).Select(f => (Vector3?)(f.GlobalPosition + Vector3.Up * f.BodyHeight)))
            .OfType<Vector3>();
        return perches
            .Where(p => p.Y - from.Y > 0.5f && p.Y - from.Y < reach && to.Y - p.Y < reach &&
                        new Vector2(to.X - p.X, to.Z - p.Z).Length() < 7f)
            .OrderBy(p => p.DistanceTo(to))
            .Cast<Vector3?>().FirstOrDefault();
    }

    /// <summary>Distance from a point to an element; big ones (walls, platforms) count from their surface.</summary>
    public static float Distance(Affordance a, Vector3 point)
    {
        if (a.Element is HiddenPlatform h) return h.ClosestPointTo(point).DistanceTo(point);
        if (a.Element is ClingSurface c) return Mathf.Max(0, c.GlobalPosition.DistanceTo(point) - c.Size.X / 2);
        if (a.Element is TongueTarget t) return Mathf.Min(t.GrabPoint.DistanceTo(point), a.Spot.DistanceTo(point));
        return a.Element.GlobalPosition.DistanceTo(point);
    }
}
