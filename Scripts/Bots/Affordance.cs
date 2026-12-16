using Godot;
using System;

namespace CoopWalk.Bots;

/// <summary>The ways a fairy can act on a puzzle element. Each one has a <see cref="BotTask"/> that carries it out.</summary>
public enum AffordanceKind
{
    StandOn,    // walk (or fly) onto it and stay: plates, the caged flower
    Hang,       // Heavy hangs on a rope
    ThrowAt,    // Heavy throws a stone, or Small, at a jar
    ThrowSmall, // Heavy throws Small onto a plate she cannot walk to
    CarryStone, // Heavy carries a stone onto a plate that needs one
    Channel,    // Swift grows a seed or a branch, Lantern lights hidden things
    Cling,      // Heavy clings to a spiny wall, as a perch for flyers
    Mount,      // Small rides an animal
    Tongue,     // Small, on the frog, catches something with its tongue and reels it in
    RideLift,   // a friend of Swift stands on a seed's pad and rides it up to what it reaches
}

/// <summary>
/// One thing a fairy CAN do in the level: which element, how, and who is able to. The oracle
/// (<see cref="PuzzleOracle"/>) knows them all and which door each one feeds; a bot's own mind
/// only learns about them through hints. Built by <see cref="AffordanceCatalog"/>.
/// </summary>
public sealed class Affordance
{
    public Node3D Element { get; init; }
    public AffordanceKind Kind { get; init; }

    /// <summary>The fairies who can do it on their own.</summary>
    public FairyType[] Who { get; init; } = Array.Empty<FairyType>();

    /// <summary>Short name for the bot's log and the help prompt, e.g. "rope".</summary>
    public string Label { get; init; } = "";

    /// <summary>Whether it already did its job (a broken jar, a pressed plate). Null: never "done", only held.</summary>
    public Func<bool> Done { get; init; }

    /// <summary>
    /// The goal this element works toward (a door it triggers, a bridge, a chest), or null: a decoy or a
    /// helper for others. See <see cref="PuzzleOracle.Solved"/>.
    /// </summary>
    public Node3D Opens { get; set; }

    /// <summary>Where a fairy has to be, when it is not the element itself (the near edge of a bridge).</summary>
    public Func<Vector3> SpotAt { get; init; }

    /// <summary>Where a fairy stands on it, for elements that are walked onto (else the element's position).</summary>
    public Vector3 Spot => SpotAt?.Invoke() ?? Element.GlobalPosition;

    public bool IsDone => Done?.Invoke() ?? false;

    public bool CanBeDoneBy(FairyType fairy) => Array.IndexOf(Who, fairy) >= 0;

    public override string ToString() => $"{Label} ({Element.Name})";
}
