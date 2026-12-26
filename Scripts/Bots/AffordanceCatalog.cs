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
    private static readonly FairyType[] NotSmall = { FairyType.Heavy, FairyType.Swift, FairyType.Lantern };
    private static readonly FairyType[] Heavy = { FairyType.Heavy };
    private static readonly FairyType[] Small = { FairyType.Small };
    private static readonly FairyType[] Swift = { FairyType.Swift };
    private static readonly FairyType[] Lantern = { FairyType.Lantern };

    private static readonly List<Func<Node, IEnumerable<Affordance>>> Readers = new()
    {
        Read<PressurePlate>(p => p.RequiresObject
            ? new[] { New(p, AffordanceKind.CarryStone, Heavy, "plate", () => p.IsActive) }
            : p.Stiff ? new[] { New(p, AffordanceKind.StandOn, NotSmall, "plate", () => p.IsActive) }
            : new[]
            {
                New(p, AffordanceKind.StandOn, Anyone, "plate", () => p.IsActive),
                New(p, AffordanceKind.ThrowSmall, Heavy, "plate", () => p.IsActive),
            }),
        Read<PullRope>(r => new[] { New(r, AffordanceKind.Hang, Heavy, "rope", () => r.Turns?.Right ?? r.IsActive) }),
        Read<Jar>(j => new[] { New(j, AffordanceKind.ThrowAt, Heavy, "jar", () => j.Broken) }),
        Read<FlowerSwitch>(f => new[] { New(f, AffordanceKind.StandOn, Small, "caged flower", () => f.On) }),
        Read<GrowPlant>(p => new[] { New(p, AffordanceKind.Channel, Swift, "seed", null) }),
        Read<GrowBranch>(b => new[] { New(b, AffordanceKind.Channel, Swift, "golden mark", null) }),
        Read<HiddenPlatform>(h => new[] { New(h, AffordanceKind.Channel, Lantern, "hidden platform", null) }),
        Read<LightClue>(c => new[] { New(c, AffordanceKind.Channel, Lantern, "dark wall", null) }),
        Read<LightChest>(c => new[] { New(c, AffordanceKind.Channel, Lantern, "dark nook", () => c.Found) }),
        Read<ClingSurface>(c => new[] { New(c, AffordanceKind.Cling, Heavy, "spiny wall", () => c.Slippery) }),
        Read<NightFlower>(f => new[] { New(f, AffordanceKind.Channel, Lantern, "mandacaru flower", () => !f.Calls) }),
        Read<SpineFruit>(f => new[] { New(f, AffordanceKind.StandOn, Small, "mandacaru fruit", () => f.Stage != SpineFruit.Stages.Fallen) }),
        Read<AnimalMount>(m => m switch
        {
            { Saddled: false } => Array.Empty<Affordance>(),
            { Asleep: true } => new[]
            {
                New(m, AffordanceKind.Channel, Lantern, "sleeping frog", () => !m.Asleep),
                New(m, AffordanceKind.Mount, Small, "frog", null),
            },
            _ => new[] { New(m, AffordanceKind.Mount, Small, "frog", null) },
        }),
        Read<SwingBridge>(b => new[]
        {
            New(b, AffordanceKind.Tongue, Small, "broken bridge", () => b.Locked, () => b.TongueSpot),
            New(b, AffordanceKind.CarryStone, Heavy, "bridge end", () => b.Locked, () => b.RestEnd),
        }),
        Read<Gourd>(g => new[] { New(g, AffordanceKind.Tongue, Small, "gourd", () => g.Broken) }),
        Read<TreasureChest>(c => c switch
        {
            // One nobody has found yet is nothing to act on
            { Relic: true } => new[] { New(c, AffordanceKind.StandOn, Anyone, "chest", () => c.Opened || c.Veiled) },
            // The hub's nook is practice, so there the bots do know where to shine
            { Veiled: true } => new[]
            {
                New(c, AffordanceKind.Channel, Lantern, "dark nook", () => !c.Veiled),
                New(c, AffordanceKind.StandOn, Anyone, "chest", () => c.Opened || c.Veiled),
            },
            _ => new[] { New(c, AffordanceKind.RideLift, Riders, "chest", () => c.Opened) },
        }),
    };

    // Who can ride a seed's pad up: everyone but Swift, who grows it
    private static readonly FairyType[] Riders = { FairyType.Heavy, FairyType.Small, FairyType.Lantern };
    // A frog this close to a tongue target is how to get there
    private const float FrogReach = 60f;

    /// <summary>Every affordance in the level, each linked to the door it opens.</summary>
    public static List<Affordance> Build(Node level)
    {
        var nodes = level.FindChildren("*", "", true, false);
        var list = nodes.SelectMany(n => Readers.SelectMany(read => read(n))).ToList();
        foreach (var door in nodes.OfType<Door>())
            foreach (var path in door.Triggers)
                if (door.GetNodeOrNull(path) is Node3D trigger)
                    foreach (var a in list.Where(a => a.Element == trigger || a.Element is PullRope { Turns: { } stone } && stone == trigger)) a.Opens = door;
        // Goals that are their own element (a bridge to lock, a chest to open)
        foreach (var a in list.Where(a => a.Element is SwingBridge or TreasureChest or SpineFruit)) a.Opens = a.Element;
        foreach (var chest in nodes.OfType<TreasureChest>())
            foreach (var a in list.Where(a => a.Element == chest.GetNodeOrNull(chest.Key))) a.Opens = chest; // the jar it is in
        // The fruit's flower, and the gourd that waters it
        foreach (var fruit in nodes.OfType<SpineFruit>())
            if (fruit.GetNodeOrNull(fruit.Flower) is NightFlower flower)
                foreach (var a in list.Where(a => a.Element == flower || a.Element == flower.GetNodeOrNull(flower.Water))) a.Opens = fruit;
        // The saddled frog (and waking it up) is how Small gets the bridge up
        foreach (var bridge in nodes.OfType<SwingBridge>())
            foreach (var a in list.Where(a => a.Element is AnimalMount m && m.GlobalPosition.DistanceTo(bridge.TongueSpot) < FrogReach))
                a.Opens ??= bridge;
        return list;
    }

    private static Func<Node, IEnumerable<Affordance>> Read<T>(Func<T, IEnumerable<Affordance>> read) where T : Node =>
        node => node is T element ? read(element) : Enumerable.Empty<Affordance>();

    private static Affordance New(Node3D element, AffordanceKind kind, FairyType[] who, string label, Func<bool> done, Func<Vector3> spot = null) =>
        new() { Element = element, Kind = kind, Who = who, Label = label, Done = done, SpotAt = spot };
}
