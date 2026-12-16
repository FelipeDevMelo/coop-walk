using Godot;

namespace CoopWalk.Bots;

/// <summary>How a task is going after a frame.</summary>
public enum TaskStatus
{
    Working, // getting there, setting up
    Holding, // doing its job (on the plate, hanging, light on): stays until the mind lets go
    Done,    // finished for good (the jar is broken)
    Failed,  // could not do it (no way there, missed too often)
}

/// <summary>
/// One way of acting on an element, carried out with the bot's own abilities through her
/// <see cref="BotIntent"/> and the host's systems. Host only. A task never knows whether it is the
/// right thing to do: the mind (<see cref="BotMind"/>) decides that and how long to keep at it.
/// </summary>
public abstract class BotTask
{
    // Getting no closer than this for this long means she cannot get there
    private const float NoProgressSeconds = 6f;
    private const float ProgressStep = 0.5f;

    public Affordance Target { get; }
    protected FairyCharacter Me { get; private set; }
    protected BotDirector Director { get; private set; }
    protected Game Game => Director.Game;

    /// <summary>A player asked for it: it may borrow a friend who is busy with her own ideas.</summary>
    public bool Commanded { get; set; }

    /// <summary>How far off her throws can be (0: perfect), set by the mind.</summary>
    public float AimError { get; set; }

    /// <summary>Seconds since the task started.</summary>
    public float Age { get; private set; }

    private float _best = float.MaxValue;
    private float _stalled;

    protected BotTask(Affordance target) => Target = target;

    public void Start(FairyCharacter me, BotDirector director)
    {
        Me = me;
        Director = director;
        OnStart();
    }

    public TaskStatus Step(float dt)
    {
        Age += dt;
        return Run(dt);
    }

    protected virtual void OnStart() { }

    protected abstract TaskStatus Run(float dt);

    /// <summary>Let go of everything the task holds. The intent is cleared by the mind afterwards.</summary>
    public virtual void Stop() { }

    /// <summary>Why the task failed, for the log.</summary>
    public string FailReason { get; private set; } = "";

    protected TaskStatus Fail(string why)
    {
        FailReason = why;
        return TaskStatus.Failed;
    }

    /// <summary>Short description for the log, e.g. "hangs on the rope".</summary>
    public abstract string Describe { get; }

    /// <summary>
    /// Walks (or flies) toward a point; true once within <paramref name="stop"/> horizontally and
    /// roughly at its height. <see cref="Stuck"/> turns true when she stops getting closer.
    /// </summary>
    protected bool Reach(Vector3 spot, float stop, bool fly = false, float height = 1.2f)
    {
        var d = spot - Me.GlobalPosition;
        float flat = new Vector2(d.X, d.Z).Length();
        bool there = flat <= stop + 0.15f && Mathf.Abs(d.Y) < height;
        Me.Intent.Goal = spot;
        Me.Intent.StopDistance = stop;
        Me.Intent.MayFly = fly && Me.Energy > 0.1f;
        float distance = d.Length();
        if (there || distance < _best - ProgressStep)
        {
            _best = Mathf.Min(_best, distance);
            _stalled = 0;
        }
        else _stalled += (float)Me.GetPhysicsProcessDeltaTime();
        return there;
    }

    /// <summary>She has been trying to get somewhere without getting closer.</summary>
    protected bool Stuck => _stalled > NoProgressSeconds;

    protected void ResetProgress()
    {
        _best = float.MaxValue;
        _stalled = 0;
    }

    /// <summary>Stand still, facing a point.</summary>
    protected void StandFacing(Vector3 point)
    {
        Me.Intent.Goal = null;
        Me.Intent.LookAt = point;
        Me.FollowTarget = null;
    }

    /// <summary>Whether a fairy of this kind can fly up to a point (Swift and Lantern have real flight).</summary>
    protected bool CanFly => Me.Fairy is FairyType.Swift or FairyType.Lantern;
}
