using Godot;

namespace CoopWalk.Bots;

/// <summary>
/// What a bot's mind asks of her body this frame, read by <see cref="FairyCharacter"/> and
/// <see cref="FairySpecialMoves"/> where a player's input would be. Host only. Cleared by the mind
/// when she has nothing to do, so the old follow / wait behaviour applies.
/// </summary>
public sealed class BotIntent
{
    /// <summary>Where to go, or null to follow the leader (or wait) as before.</summary>
    public Vector3? Goal { get; set; }

    /// <summary>How close to the goal is close enough (horizontally).</summary>
    public float StopDistance { get; set; } = 0.6f;

    /// <summary>Allowed to fly up toward a goal above her.</summary>
    public bool MayFly { get; set; }

    /// <summary>Flying up from a perch: take off where she stands instead of walking closer first.</summary>
    public bool TakeOffHere { get; set; }

    /// <summary>Face this point when standing still (looking at what she thinks about).</summary>
    public Vector3? LookAt { get; set; }

    /// <summary>Heavy: start clinging to the wall in front of her / hang on the rope in reach.</summary>
    public bool Cling { get; set; }
    public bool Hang { get; set; }

    /// <summary>Heavy, while clinging: creep input (x along the wall, y down), like a stick.</summary>
    public Vector2 Creep { get; set; }

    /// <summary>Allowed to step off a high edge (down from the chest's pillar); normally she never does.</summary>
    public bool MayDrop { get; set; }

    /// <summary>Walk in a straight line, not by the map (into a gap too low to be on it).</summary>
    public bool Straight { get; set; }

    /// <summary>Keep a special state (clinging, hanging) even while she has a leader.</summary>
    public bool Hold { get; set; }

    public bool Active => Goal != null || LookAt != null || Cling || Hang || Hold;

    public void Clear()
    {
        Goal = null;
        LookAt = null;
        StopDistance = 0.6f;
        MayFly = TakeOffHere = Cling = Hang = Hold = MayDrop = Straight = false;
        Creep = Vector2.Zero;
    }
}
