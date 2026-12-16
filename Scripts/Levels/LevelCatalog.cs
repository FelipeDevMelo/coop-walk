using Godot;
using CoopWalk.Levels.Labs;
using System;

namespace CoopWalk.Levels;

/// <summary>
/// Every level the game can load, in the order the menu lists them. Adding a level means adding
/// one line here. The first entry is the default.
/// </summary>
public static class LevelCatalog
{
    public sealed record Entry(string Id, string Name, Func<Level> Create);

    public static readonly Entry[] All =
    {
        new("forest", "The forest (hub + Caatinga)", () => new Forest()),
        new("mandacaru", "Level 1: Mandacaru (preview)", () => new Mandacaru.MandacaruLevel()),
        new("caatinga", "Caatinga only", () => Scene("res://Levels/Caatinga.tscn")),
        new("test", "Test course", () => new TestCourse()),
        new("heavylab", "Heavy lab (mechanics)", () => new HeavyLab()),
        new("smalllab", "Small lab (mechanics)", () => new SmallLab()),
        new("swiftlab", "Swift lab (mechanics)", () => new SwiftLab()),
        new("lanternlab", "Lantern lab (mechanics)", () => new LanternLab()),
        new("stylelab", "Style lab (art test)", () => new StyleLab()),
    };

    /// <summary>Position of a level in <see cref="All"/>, or -1.</summary>
    public static int IndexOf(string id) => Array.FindIndex(All, e => e.Id == id);

    /// <summary>A new instance of the level; the default one for an unknown id.</summary>
    public static Level Create(string id) => All[Math.Max(IndexOf(id), 0)].Create();

    private static Level Scene(string path) => GD.Load<PackedScene>(path).Instantiate<Level>();
}
