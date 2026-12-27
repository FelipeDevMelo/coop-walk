using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// What a bot thinks of doing next, with only what the oracle's hint level lets her see: nothing at
/// first, then whatever is near her (right or wrong), then what matters for the group's goal. She
/// remembers what failed for a while, leaves alone what a friend is doing, and sees teamwork chances:
/// taking a friend's place on a plate, or offering herself to be thrown. Part of <see cref="BotMind"/>.
/// </summary>
public sealed class BotIdeas
{
    private const float CuriousRadius = 10f; // what she notices around her
    private const float HelpRadius = 12f;    // what she looks for around a friend who asked

    private readonly BotMind _mind;
    private readonly BotDirector _director;
    private readonly RandomNumberGenerator _rng = new();
    private readonly Dictionary<Affordance, float> _avoidUntil = new();
    private float _clock;

    public BotIdeas(BotMind mind, BotDirector director)
    {
        _mind = mind;
        _director = director;
    }

    private FairyCharacter Me => _mind.Me;
    private PuzzleOracle Oracle => _director.Oracle;

    public void Tick(float dt) => _clock += dt;

    /// <summary>Leave this alone for a while (it just failed, or it is done for now).</summary>
    public void Avoid(Affordance a, float seconds) => _avoidUntil[a] = _clock + seconds;

    /// <summary>The way of acting on an element with her own abilities.</summary>
    public static BotTask TaskFor(Affordance target) => target.Kind switch
    {
        AffordanceKind.StandOn => new StandOnTask(target),
        AffordanceKind.Hang => new HangTask(target),
        AffordanceKind.ThrowAt or AffordanceKind.ThrowSmall => new ThrowTask(target),
        AffordanceKind.CarryStone => new CarryStoneTask(target),
        AffordanceKind.Channel when target.Element is NightFlower => new LightFlowerTask(target),
        AffordanceKind.Channel => new ChannelTask(target),
        AffordanceKind.Cling => new ClingTask(target),
        AffordanceKind.Tongue => new TongueTask(target),
        AffordanceKind.RideLift => new RideLiftTask(target),
        _ => new MountTask(target),
    };

    /// <summary>Her next idea at the current hint level, or null. A trial is only a "let's see".</summary>
    public BotTask Next(out bool trial)
    {
        int tier = Oracle.Tier;
        trial = false;
        Affordance pick = null;
        if (tier >= 2 && _rng.Randf() < (tier == 2 ? 0.6f : 1f))
            pick = Choose(Oracle.RelevantTo(Oracle.Goal, Me.Fairy), direct: tier >= 3);
        if (pick == null && tier >= 1 && _rng.Randf() < 0.4f)
        {
            pick = Choose(Oracle.Near(Me.GlobalPosition, CuriousRadius, Me.Fairy), direct: false);
            trial = pick != null;
        }
        if (pick != null)
        {
            var task = TaskFor(pick);
            // Her first throws are rough guesses; with stronger hints she takes more care
            task.AimError = tier <= 1 ? 0.2f : tier == 2 ? 0.12f : 0.06f;
            return task;
        }
        return tier >= 2 ? Relieve() ?? Offer() : null;
    }

    /// <summary>The best thing to do near a friend who asked her over, or null.</summary>
    public Affordance Around(Vector3 at) =>
        Oracle.RelevantTo(Oracle.Goal, Me.Fairy).Where(a => a.Element.GlobalPosition.DistanceTo(at) < HelpRadius)
            .Concat(Oracle.Near(at, HelpRadius, Me.Fairy))
            .Where(Worth).OrderBy(a => a.Element.GlobalPosition.DistanceTo(at))
            .FirstOrDefault(a => _director.CanReach(Me, a));

    /// <summary>
    /// A plate under her feet that holds a closed door (a player left her there, or she was thrown
    /// onto it): she understands she is needed there.
    /// </summary>
    public Affordance PlateUnderFeet() =>
        Oracle.All.FirstOrDefault(a => a.Kind == AffordanceKind.StandOn && a.Element is PressurePlate p &&
                                       a.Opens is Door { Open: false } && _director.ClaimedBy(a) == null &&
                                       p.GetOverlappingBodies().Contains(Me));

    /// <summary>Something to glance at: a thing she could do, or a friend. False when there is nothing.</summary>
    public bool LookAround(out Vector3 at)
    {
        var near = Oracle.Near(Me.GlobalPosition, CuriousRadius, Me.Fairy).ToList();
        var friends = _director.Humans.Where(h => h.GlobalPosition.DistanceTo(Me.GlobalPosition) < 15f).ToList();
        at = Vector3.Zero;
        if (near.Count > 0 && _rng.Randf() < 0.6f) at = near[_rng.RandiRange(0, near.Count - 1)].Element.GlobalPosition;
        else if (friends.Count > 0) at = friends[_rng.RandiRange(0, friends.Count - 1)].GlobalPosition;
        else return false;
        return true;
    }

    /// <summary>Something worth doing from a list: not done, not taken by another bot, not a recent failure.</summary>
    private Affordance Choose(IEnumerable<Affordance> options, bool direct)
    {
        var fit = options.Where(Worth).OrderBy(a => a.Element.GlobalPosition.DistanceTo(Me.GlobalPosition)).ToList();
        if (fit.Count == 0) return null;
        if (direct) return fit.FirstOrDefault(a => _director.CanReach(Me, a)) ?? fit[0];
        return fit[_rng.RandiRange(0, Mathf.Min(fit.Count, 3) - 1)];
    }

    private bool Worth(Affordance a) =>
        !a.IsDone && !(_avoidUntil.TryGetValue(a, out float until) && until > _clock) &&
        _director.ClaimedBy(a) is null && _director.CanAttempt(Me, a);

    /// <summary>
    /// A friend holds a plate anyone could hold, while something only she can do is waiting:
    /// take her place on the plate.
    /// </summary>
    private BotTask Relieve()
    {
        foreach (var friend in _director.Minds)
        {
            if (friend == _mind || friend.Task is not StandOnTask { Target: { Element: PressurePlate } plate } ||
                !plate.CanBeDoneBy(Me.Fairy) || _director.ClaimedBy(plate) != friend) continue;
            bool needed = Oracle.RelevantTo(Oracle.Goal, friend.Me.Fairy)
                .Any(a => a.Kind != AffordanceKind.StandOn && _director.ClaimedBy(a) == null && !a.CanBeDoneBy(Me.Fairy));
            if (!needed) continue;
            GD.Print($"Bot {Me.Stats.DisplayName}: takes {friend.Me.Stats.DisplayName}'s place on the {plate.Label}");
            return new StandOnTask(plate);
        }
        return null;
    }

    /// <summary>Small offers herself to a Heavy player when a plate is out of everyone's reach.</summary>
    private BotTask Offer()
    {
        var heavy = _director.Game.Roster[FairyType.Heavy];
        if (Me.Fairy != FairyType.Small || heavy.IsBot || heavy.GlobalPosition.DistanceTo(Me.GlobalPosition) > 25f) return null;
        var plate = Oracle.RelevantTo(Oracle.Goal, FairyType.Heavy)
            .FirstOrDefault(a => a.Kind == AffordanceKind.ThrowSmall && _director.ClaimedBy(a) == null && !_director.CanReach(Me, a));
        return plate == null ? null : new OfferTask(plate, heavy);
    }
}
