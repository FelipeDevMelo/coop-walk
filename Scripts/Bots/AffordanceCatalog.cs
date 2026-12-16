using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// What each kind of puzzle element lets the fairies do. One reader per element type: a new
/// element (a frog tongue, a broken bridge) adds one line here and, if it needs a new way of acting,
/// an <see cref="AffordanceKind"/> with its <see cref="BotTask"/>. Every peer can build the list
/// (clients use it for the help prompt); only the host's bots act on it.
/// </summary>
public static class AffordanceCatalog
{
    private static readonly FairyType[] Anyone = { FairyType.Heavy, FairyType.Small, FairyType.Swift, FairyType.Lantern };
    private static readonly FairyType[] Heavy = { FairyType.Heavy };
    private static readonly FairyType[] Small = { FairyType.Small };
    private static readonly FairyType[] Swift = { FairyType.Swift };
    private static readonly FairyType[] Lantern = { FairyType.Lantern };

    private static readonly List<Func<Node, IEnumerable<Affordance>>> Readers = new()
    {
        Read<PressurePlate>(p => p.RequiresObject
            ? new[] { New(p, AffordanceKind.CarryStone, Heavy, "plate", () => p.IsActive) }
            : new[]
            {
                New(p, AffordanceKind.StandOn, Anyone, "plate", () => p.IsActive),
                New(p, AffordanceKind.ThrowSmall, Heavy, "plate", () => p.IsActive),
            }),
        Read<PullRope>(r => new[] { New(r, AffordanceKind.Hang, Heavy, "rope", () => r.IsActive) }),
        Read<Jar>(j => new[] { New(j, AffordanceKind.ThrowAt, Heavy, "jar", () => j.Broken) }),
        Read<FlowerSwitch>(f => new[] { New(f, AffordanceKind.StandOn, Small, "caged flower", () => f.On) }),
        Read<GrowPlant>(p => new[] { New(p, AffordanceKind.Channel, Swift, "seed", null) }),
        Read<GrowBranch>(b => new[] { New(b, AffordanceKind.Channel, Swift, "golden mark", null) }),
        Read<HiddenPlatform>(h => new[] { New(h, AffordanceKind.Channel, Lantern, "hidden platform", null) }),
        Read<LightClue>(c => new[] { New(c, AffordanceKind.Channel, Lantern, "dark wall", null) }),
        Read<LightChest>(c => new[] { New(c, AffordanceKind.Channel, Lantern, "dark nook", () => c.Found) }),
        Read<ClingSurface>(c => new[] { New(c, AffordanceKind.Cling, Heavy, "spiny wall", null) }),
        Read<AnimalMount>(m => new[] { New(m, AffordanceKind.Mount, Small, "frog", null) }),
    };

    /// <summary>Every affordance in the level, each linked to the door it opens.</summary>
    public static List<Affordance> Build(Node level)
    {
        var nodes = level.FindChildren("*", "", true, false);
        var list = nodes.SelectMany(n => Readers.SelectMany(read => read(n))).ToList();
        foreach (var door in nodes.OfType<Door>())
            foreach (var path in door.Triggers)
                if (door.GetNodeOrNull(path) is Node3D trigger)
                    foreach (var a in list.Where(a => a.Element == trigger)) a.Opens = door;
        return list;
    }

    private static Func<Node, IEnumerable<Affordance>> Read<T>(Func<T, IEnumerable<Affordance>> read) where T : Node =>
        node => node is T element ? read(element) : Enumerable.Empty<Affordance>();

    private static Affordance New(Node3D element, AffordanceKind kind, FairyType[] who, string label, Func<bool> done) =>
        new() { Element = element, Kind = kind, Who = who, Label = label, Done = done };
}
