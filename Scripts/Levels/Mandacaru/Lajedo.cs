using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// A detour on the plateau: tall worn rocks, each with a painted clay jar on top. Jaru breaks a jar by
/// throwing a stone (or Sumare) at it, from well back so that it comes down on it; only the sun's holds a chest, as the painting in the
/// <see cref="PaintedCave"/> says, and the others are empty. The chest is on the tallest rock, two
/// flights up: Ipe holds a branch halfway.
/// </summary>
public static class Lajedo
{
    public static readonly Vector2 Center = new(58, -177);
    private const float Ground = Terrain.FarShelf + Terrain.PlateauHeight;
    // The same climb as the palisade's tower: a flight rises 4.2 m
    private const float SunTall = 7.2f, SunWide = 4.2f, BranchTop = 3.65f;

    public static readonly Vector3 SunRock = new(Center.X, Ground, Center.Y);

    public static void Build(Node level, ForestKit kit)
    {
        var rock = Organic.Rock();
        Rock(level, rock, "Sun", SunRock, SunTall, SunWide);
        foreach (var (mark, x, z, tall) in new[] { ("Moon", -9f, 7f, 5f), ("Water", 9.5f, 5.5f, 5.8f), ("Spiral", -8.5f, -8f, 6.3f), ("Hand", 8f, -8.5f, 4.8f) })
            Rock(level, rock, mark, SunRock + new Vector3(x, 0, z), tall, 2.8f);

        level.AddChild(new TreasureChest
        {
            Name = "LajedoChest", Relic = true, Veiled = true, Key = "../JarSun", Position = SunRock + Vector3.Up * SunTall, Rotation = new Vector3(0, -Mathf.Pi / 2, 0),
        });
        var branch = new Vector3(2.4f, 0.3f, 2.8f);
        level.AddChild(new GrowBranch
        {
            Name = "LajedoBranch", Position = SunRock + new Vector3(-SunWide / 2 - 0.35f, BranchTop - branch.Y / 2, 0),
            Rotation = new Vector3(0, -Mathf.Pi / 2, 0), Size = branch,
        });
        foreach (var (name, x, z) in new[] { ("StoneJarsA", -19f, 4.5f), ("StoneJarsB", -5f, 15f), ("StoneJarsC", -18f, -4f) })
            level.AddChild(new HeavyObject { Name = name, DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = SunRock + new Vector3(x, 0.8f, z) });

        // The way in from the trail
        Blocks.Beacon(level, Terrain.On(12.5f, -161.5f), 3f);
        Blocks.Beacon(level, SunRock + new Vector3(-16, 0, 6.5f), 3f);
        var random = new RandomNumberGenerator { Seed = 71 };
        for (int i = 0; i < 40; i++)
        {
            float a = i * 2.4f, r = random.RandfRange(4.6f, 17f);
            var at = SunRock + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            if (Detours.Distance(at.X, at.Z) < 2) continue;
            kit.Place(level, i % 4 == 0 ? "rock" : "grass_tuft", at, a, random.RandfRange(0.6f, 1.4f));
        }
    }

    /// <summary>A weathered column, wider at the foot, with its jar.</summary>
    private static void Rock(Node level, Material rock, string mark, Vector3 foot, float tall, float wide)
    {
        const float sunk = 1.5f;
        Blocks.Solid(level, $"Lajedo{mark}", foot + Vector3.Up * (tall - sunk) / 2, new Vector3(wide, tall + sunk, wide));
        Organic.Add(level, Organic.Shell(tall + sunk - 0.04f,
            y => y > tall + sunk - 0.1f ? 0 : wide * 0.56f + 0.9f * Mathf.Exp(-y * 0.7f) - 0.12f * Mathf.Sin(y * 1.6f), 0.15f, foot.X), rock, foot + Vector3.Down * sunk);
        level.AddChild(new Jar { Name = $"Jar{mark}", Size = 2f, ReturnsStone = true, Mark = mark.ToLowerInvariant(), Position = foot + Vector3.Up * tall });
        level.AddChild(new OmniLight3D { Position = foot + new Vector3(0, tall + 3.2f, 1.4f), LightColor = new Color("FFD9A0"), LightEnergy = 1.4f, OmniRange = 6f });
    }
}
