using Godot;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// The "fairy" brain of one bot: she knows her own abilities but not the solution. Every few seconds
/// she thinks, with only what the oracle's hint level lets her see: at first she just looks around,
/// then tries things near her (often the wrong ones), then goes for what matters, and in the end acts
/// directly. A player's request skips the guessing. Host only; one per fairy.
/// </summary>
public sealed class BotMind
{
    private const float TrialSeconds = 9f;     // how long a "let's see what this does" lasts
    private const float StayNearDoor = 12f;    // a door that closes again is held while a player is this close
    private const float HelperHoldSeconds = 60f;
    private const float GiveUpSeconds = 90f;      // still not there after this long: something is wrong

    private readonly FairyCharacter _me;
    private readonly BotDirector _director;
    private readonly RandomNumberGenerator _rng = new();
    private readonly BotIdeas _ideas;

    private BotTask _task;
    private bool _trial;
    private bool _commanded;
    private Node3D _goalAtStart;
    private FairyCharacter _friend; // asked her to come and help
    private float _friendTime;
    private Vector3? _lookAt;
    private float _think;
    private float _moodTime;

    public BotMind(FairyCharacter me, BotDirector director)
    {
        _me = me;
        _director = director;
        _ideas = new BotIdeas(this, director);
        _think = _rng.RandfRange(1f, 3f);
    }

    public FairyCharacter Me => _me;
    public BotTask Task => _task;

    /// <summary>Doing only her own ideas (not a player's request): a request may take her away from them.</summary>
    public bool Interruptible => _me.IsBot && !_commanded && _friend == null;

    /// <summary>Free to be asked for something new (no request of a player in progress).</summary>
    public bool Available => _me.IsBot && !_commanded && _friend == null && !ParkedBusy && _director.ReservedBy(_me) == null;

    private PuzzleOracle Oracle => _director.Oracle;
    private string Name => _me.Stats.DisplayName;

    // ---------------------------------------------------------------- every frame

    public void Step(float dt)
    {
        _ideas.Tick(dt);
        if (_moodTime > 0 && (_moodTime -= dt) <= 0) _me.Emote.Mood = BotMood.None;
        if (!_me.IsBot)
        {
            Forget();
            return;
        }
        // Waiting to be picked up and thrown by Heavy: stand still
        if (_director.ReservedBy(_me) is { } holder && holder != _me)
        {
            if (_task != null) Finish(0);
            _me.Intent.Clear();
            _me.FollowTarget = null;
            _me.Intent.LookAt = holder.GlobalPosition;
            return;
        }
        if (_task != null)
        {
            Run(dt);
            return;
        }
        _me.Intent.Clear();
        _me.Intent.LookAt = _lookAt;
        if (_friend != null)
        {
            ComeToFriend(dt);
            return;
        }
        if (_ideas.PlateUnderFeet() is { } plate)
        {
            Start(new StandOnTask(plate), trial: false, commanded: false);
            return;
        }
        if (ParkedBusy || (_think -= dt) > 0) return;
        _think = _rng.RandfRange(2.5f, 5f);
        Think();
    }

    /// <summary>Every few seconds: act on an idea, or look around.</summary>
    private void Think()
    {
        if (_ideas.Next(out bool trial) is { } task) Start(task, trial, commanded: false);
        else if (_ideas.LookAround(out var at))
        {
            _lookAt = at;
            if (Oracle.Goal != null && _rng.Randf() < 0.35f) Feel(BotMood.Thinking, 2f);
        }
    }

    private void Run(float dt)
    {
        var status = _task.Step(dt);
        if (_task is ThrowTask { JustMissed: true })
        {
            GD.Print($"Bot {Name}: missed, tries again");
            Feel(BotMood.Puzzled, 1.5f);
        }
        switch (status)
        {
            case TaskStatus.Done:
                GD.Print($"Bot {Name}: done, {_task.Describe}");
                Feel(BotMood.Happy, 2.5f);
                Finish(30f);
                break;
            case TaskStatus.Failed:
                GD.Print($"Bot {Name}: gives up, {_task.Describe} ({_task.FailReason})");
                Feel(BotMood.Puzzled, 3f);
                Finish(40f);
                break;
            case TaskStatus.Holding when !KeepHolding():
                Finish(20f);
                break;
            case TaskStatus.Working when _task.Age > (_trial ? TrialSeconds * 2 : GiveUpSeconds):
                GD.Print($"Bot {Name}: loses interest, {_task.Describe}");
                Feel(_trial ? BotMood.Thinking : BotMood.Puzzled, 2f);
                Finish(30f);
                break;
        }
    }

    /// <summary>Whether a task that is doing its job should go on.</summary>
    private bool KeepHolding()
    {
        var target = _task.Target;
        if (target == null) return true; // helping a friend carry: until she lets go
        if (target.Element is PullRope { Turns.Right: true }) return false; // any longer and it turns too far
        // A friend took over the plate: free to do what only she can do
        if (target.Element is PressurePlate plate && _director.ClaimedBy(target) != this &&
            plate.GetOverlappingBodies().Any(b => b is FairyCharacter f && f != _me))
        {
            GD.Print($"Bot {Name}: leaves the {target.Label} to a friend");
            return false;
        }
        if (_trial)
        {
            if (_task.Age < TrialSeconds) return true;
            // Noticing that it did something: now she knows, and keeps at it
            if (target.Opens != null && !PuzzleOracle.Solved(target.Opens) && target.IsDone)
            {
                GD.Print($"Bot {Name}: notices the {target.Label} does something");
                Feel(BotMood.Idea, 2.5f);
                _trial = false;
                return true;
            }
            Feel(BotMood.Thinking, 2f);
            return false;
        }
        if (target.Opens is { } goal and not Door) return !PuzzleOracle.Solved(goal);
        if (target.Opens is Door door)
        {
            if (!door.Open) return true;
            if (door.StaysOpen || door.Latched)
            {
                Feel(BotMood.Happy, 2.5f);
                return false;
            }
            return _director.Humans.Any(h => h.GlobalPosition.DistanceTo(door.GlobalPosition) < StayNearDoor);
        }
        // A helper (a branch, a light, a perch): while the group is still at the same goal
        return Oracle.Goal == _goalAtStart && (_commanded || _task.Age < HelperHoldSeconds);
    }

    // ---------------------------------------------------------------- requests from players

    /// <summary>A player asked her to help with this element: she goes straight for it.</summary>
    public void Command(Affordance target, FairyCharacter by)
    {
        if (_task != null) Finish(0);
        _friend = null;
        GD.Print($"Bot {Name}: {by.Stats.DisplayName} asks for help with the {target.Label}");
        Begin(target, trial: false, commanded: true);
    }

    /// <summary>What she was called for is done: back to her own ideas.</summary>
    public void Dismiss()
    {
        if (_task != null) Finish(20f);
    }

    /// <summary>A player asked her to come and help: she walks over and looks for something to do there.</summary>
    public void ComeHelp(FairyCharacter friend)
    {
        if (_task != null) Finish(0);
        _friend = friend;
        _friendTime = 0;
        Feel(BotMood.Idea, 2f);
        GD.Print($"Bot {Name}: comes to help {friend.Stats.DisplayName}");
    }

    /// <summary>A friend struggles with something too heavy: lend a hand.</summary>
    public void HelpCarry(HeavyObject heavy, FairyCharacter friend)
    {
        if (_task != null) Finish(0);
        Feel(BotMood.Idea, 2f);
        Start(new HelpCarryTask(heavy, friend), trial: false, commanded: false);
    }

    private void ComeToFriend(float dt)
    {
        _friendTime += dt;
        _me.FollowTarget = null;
        var at = _friend.GlobalPosition;
        _me.Intent.Goal = at;
        _me.Intent.StopDistance = 2.5f;
        if (_me.GlobalPosition.DistanceTo(at) > 3.5f && _friendTime < 15f) return;

        var pick = _ideas.Around(at);
        var friend = _friend;
        _friend = null;
        if (pick != null) Command(pick, friend);
        else
        {
            GD.Print($"Bot {Name}: finds nothing to do here");
            Feel(BotMood.Puzzled, 2.5f);
        }
    }

    // ---------------------------------------------------------------- tasks

    private void Begin(Affordance target, bool trial, bool commanded)
    {
        var task = BotIdeas.TaskFor(target);
        task.Commanded = commanded;
        task.AimError = 0.05f;
        Start(task, trial, commanded);
    }

    private void Start(BotTask task, bool trial, bool commanded)
    {
        _task = task;
        _trial = trial;
        _commanded = commanded;
        _goalAtStart = Oracle.Goal;
        _lookAt = null;
        if (task.Target != null) _director.Claim(task.Target, this);
        task.Start(_me, _director);
        GD.Print($"Bot {Name}: {(trial ? "tries" : "goes and")} {task.Describe}");
        Feel(trial ? BotMood.Curious : BotMood.Idea, 2.5f);
    }

    private void Finish(float avoidSeconds)
    {
        _task.Stop();
        if (_task.Target != null)
        {
            _director.Unclaim(_task.Target, this);
            if (avoidSeconds > 0) _ideas.Avoid(_task.Target, avoidSeconds);
        }
        _task = null;
        _trial = _commanded = false;
        _me.Intent.Clear();
        _think = _rng.RandfRange(1.5f, 3f);
    }

    /// <summary>A player took her over: drop every plan (what she holds stays with the player).</summary>
    private void Forget()
    {
        if (_task != null) Finish(0);
        _friend = null;
        _lookAt = null;
        _me.Intent.Clear();
        _me.Emote.Mood = BotMood.None;
    }

    /// <summary>
    /// Left doing something by a player: hanging, clinging, carrying, magic on. She keeps at it, as
    /// parked bots always did, until a request or a task of her own takes her elsewhere.
    /// </summary>
    private bool ParkedBusy =>
        _me.Hanging || _me.Clinging || _me.Carrying != null || _me.MagicActive || _me.HeldBy != null || _me.Launched;

    private void Feel(BotMood mood, float seconds)
    {
        _me.Emote.Mood = mood;
        _moodTime = seconds;
    }
}
