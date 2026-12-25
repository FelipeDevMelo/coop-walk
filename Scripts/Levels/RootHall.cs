using Godot;
using CoopWalk.Levels.Art;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Levels;

/// <summary>
/// The secret of Level 1, under the Mother Tree: a hall of roots with the whole old painting on its wall and the
/// tree's water held back. Three stones must show the figures that only Irupe's light tells, and only Jaru's
/// weight turns them; that opens a crack where Sumare frees the source, while someone Ipe lifted
/// presses the root on the ledge. Dark stones around stand for the forests still to come. No hazard: a calm place.
/// </summary>
public static class RootHall
{
    public const float Floor = -12.2f, MouthZ = 36.7f;
    private const float Radius = 11.5f, Tall = 11f, MouthTall = 3.5f;
    private const float LedgeTall = 7.3f; // well over a flight from Jaru's head (6.54 m): only the seed gets there

    public static readonly Vector3 Middle = new(0, Floor, MouthZ + Radius - 0.2f);
    /// <summary>A spot at this angle (0 the way in, 90 east) and distance from the middle.</summary>
    public static Vector3 At(float degrees, float away, float up = 0) =>
        Middle + new Vector3(Mathf.Sin(Mathf.DegToRad(degrees)), 0, -Mathf.Cos(Mathf.DegToRad(degrees))) * away + Vector3.Up * up;
    private static float Inward(float degrees) => Mathf.Pi - Mathf.DegToRad(degrees) + Mathf.Pi;

    public static readonly Vector3 Den = At(255, 8.6f), Ledge = At(125, 6.6f), Seed = At(95, 4.6f);

    public static void Build(Node level)
    {
        BuildRoom(level);
        BuildStones(level);
        BuildSource(level);
        BuildForestsToCome(level);
    }

    private static void BuildRoom(Node level)
    {
        PaintedCave.Shaped(level, "RootHallWalls", Organic.Shell(Tall, y => Radius * Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(y / Tall, 4)), 0.5f), 0.2f, 6f,
            (y, a) => y < MouthTall && Mathf.Abs(a - Mathf.Pi * 1.5f) < 0.17f), Organic.Paint("8A6A50", "9A7A5C"), Middle);
        Blocks.Solid(level, "RootHallFloor", Middle + Vector3.Down * 0.5f, new Vector3(Radius * 2 + 1, 1, Radius * 2));
        Organic.Add(level, new CylinderMesh { TopRadius = Radius, BottomRadius = Radius, Height = 0.2f, RadialSegments = 36 }, Organic.Paint("7A5A44", "8A6A50"), Middle + Vector3.Down * 0.08f);

        // The great roots come through the roof and down the walls, with sap in them
        var bark = Organic.Paint("6A4A38", "7A5A44");
        var sap = new StandardMaterial3D { AlbedoColor = new Color("8CFF8A"), EmissionEnabled = true, Emission = new Color("8CFF8A"), EmissionEnergyMultiplier = 0.9f };
        foreach (float angle in new[] { 22f, 77f, 148f, 212f, 280f, 335f })
        {
            Vector3 P(float turn, float away, float up) => At(angle + turn, away, up);
            var way = new[] { P(-20, 3f, Tall - 0.3f), P(-8, 6.4f, 9.6f), P(4, 9.3f, 6.6f), P(-3, 10.2f, 3.2f), P(3, 10.4f, 0.8f), P(8, 9.8f, -0.4f) };
            Organic.Add(level, Organic.Limb(way, 0.95f, 0.42f, angle, 9), bark);
            Organic.Add(level, Organic.Limb(System.Array.ConvertAll(way, p => p.Lerp(Middle + Vector3.Up * p.DistanceTo(p with { Y = Floor }), 0.09f)), 0.1f, 0.06f, angle, 6), sap);
        }
        foreach (var (angle, energy) in new[] { (0f, 6.5f), (60f, 9f), (120f, 9f), (240f, 9f), (300f, 9f) })
            level.AddChild(new OmniLight3D { Position = At(angle, 5.4f, 5.2f), LightColor = new Color("FFD9A0"), LightEnergy = energy, OmniRange = 14f });
        Atmosphere.Magic(level, Middle + Vector3.Up * 4, new Vector3(8, 3.5f, 8), 50);
    }

    private static void BuildStones(Node level)
    {
        var bark = Organic.Bark();
        foreach (var (name, angle, paintings, answer) in new[]
        {
            ("RootStoneA", 303f, new[] { "deer", "water", "cactus", "people" }, "cactus"),
            ("RootStoneB", 48f, new[] { "water", "people", "deer", "cactus" }, "people"),
            ("RootStoneC", 84f, new[] { "people", "cactus", "deer", "water" }, "water"),
        })
        {
            var at = At(angle, 8f);
            var rope = At(angle - 15, 6.6f);
            level.AddChild(new PullRope { Name = name + "Rope", Position = rope, Height = 3.4f, Travel = 1.1f });
            // What the rope hangs from
            Organic.Add(level, Organic.Limb(new[] { At(angle - 24, 11f, 6f), At(angle - 20, 9f, 5.6f), At(angle - 16, 7.4f, 4.5f), rope + Vector3.Up * 3.9f }, 0.4f, 0.12f, angle), bark);
            level.AddChild(new TurningStone { Name = name, Rope = $"../{name}Rope", Paintings = paintings, Answer = answer, Position = at, Rotation = new Vector3(0, Inward(angle), 0) });
            level.AddChild(new LightClue { Name = name + "Clue", Painting = answer, Width = 1.7f, Position = At(angle, 9.2f, 5.3f), Rotation = new Vector3(0, Inward(angle), 0) });
        }
    }

    private static void BuildSource(Node level)
    {
        // The crack: a hollow root lying by the west wall, behind a curtain of thin ones
        Blocks.Den(level, "RootDen", Den);
        var flesh = Organic.Paint("7A5A44", "8A6A50");
        Organic.Add(level, Organic.Shell(3f, y => 2.05f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(y / 3f, 2.6f))), 0.1f, 7f,
            (y, a) => y < Blocks.DenGap + 0.1f && Mathf.Abs(Mathf.Wrap(a, -Mathf.Pi, Mathf.Pi)) < 0.6f), flesh, Den);
        level.AddChild(new FlowerSwitch { Name = "RootFlower", Position = Den + Vector3.Up * 0.6f });
        level.AddChild(new BrambleGate
        {
            Name = "RootCurtain", Position = Den + new Vector3(2.15f, 0, 0), Rotation = new Vector3(0, Mathf.Pi / 2, 0), Size = new Vector3(3.4f, 2.1f, 0.7f), StaysOpen = true, Secret = true, After = "../RootLid",
            Triggers = new() { "../RootStoneA", "../RootStoneB", "../RootStoneC" },
        });
        var mark = WoodSign.Mark(FairyType.Small, 0.4f);
        mark.Position = Den + new Vector3(2.1f, 2.5f, 0);
        mark.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
        level.AddChild(mark);

        // The ledge, and the seed that lifts a friend to it
        Blocks.Solid(level, "RootLedge", Ledge + Vector3.Up * LedgeTall / 2, new CylinderShape3D { Radius = 1.65f, Height = LedgeTall });
        Organic.Add(level, Organic.Shell(LedgeTall, y => y > LedgeTall - 0.03f ? 0 : 1.7f + 0.5f * Mathf.Pow(1 - y / LedgeTall, 3), 0.12f, 3f), Organic.Clay(), Ledge);
        level.AddChild(new PressurePlate { Name = "RootPlate", Stiff = true, Position = Ledge + Vector3.Up * LedgeTall, Size = new Vector3(2f, 0.2f, 2f) });
        level.AddChild(new OmniLight3D { Position = Ledge + new Vector3(-1.2f, LedgeTall + 1.8f, 0), LightColor = new Color("FFD36B"), LightEnergy = 2f, OmniRange = 5f });
        level.AddChild(new GrowPlant { Name = "RootSeed", Position = Seed });

        // The old painting, whole, over a dry bed that crosses the hall
        const float tall = 7f, wide = 4.5f;
        var foot = At(180, 9.7f);
        Organic.Add(level, Organic.Shell(tall, y => wide * Mathf.Sqrt(Mathf.Max(0.02f, 1 - Mathf.Pow(y / tall, 4))), 0.06f, 2f), Organic.Paint("B98A63", "C99A70"), foot).Scale = new Vector3(1, 1, 0.16f);
        Blocks.Solid(level, "RootMural", foot + Vector3.Up * tall / 2, new Vector3(wide * 1.9f, tall, 1.1f));
        var water = new RootWater
        {
            Name = "RootWater", Position = At(180, 8.6f, 0.07f), Rotation = new Vector3(0, Mathf.Pi, 0), Size = new Vector3(3, 0.1f, 11), StaysOpen = true, Secret = true, After = "../RootCurtain",
            Banks = new[] { 1.1f, 1.9f, 2.1f, 1.5f, 0.9f, 0.75f, 0.9f, 1.5f, 2.1f, 2.2f, 1.6f, 0.2f },
            Triggers = new() { "../RootFlower", "../RootPlate" },
        };
        foreach (var (figure, x, y) in new[] { ("people", 1.75f, 4.75f), ("deer", -1.75f, 4.75f), ("water", 1.75f, 2f), ("cactus", -1.75f, 2f) })
            water.Mural.Add(RockArt.Paint(level, figure, foot + new Vector3(x, y, -0.95f), Mathf.Pi, 2.5f, RockArt.Ochre));
        var crack = new StandardMaterial3D { AlbedoColor = new Color("5A3A28") };
        Organic.Add(level, Organic.Limb(new Vector3[] { new(0.1f, 0.4f, -0.72f), new(-0.12f, 2.4f, -0.74f), new(0.1f, 4.4f, -0.74f), new(0, 6.6f, -0.66f) }, 0.07f, 0.04f, 1, 5), crack, foot);
        Organic.Add(level, Organic.Limb(new Vector3[] { new(-4f, 3.3f, -0.4f), new(-1.8f, 3.45f, -0.72f), new(1.6f, 3.3f, -0.72f), new(4f, 3.5f, -0.4f) }, 0.06f, 0.05f, 2, 5), crack, foot);
        level.AddChild(new OmniLight3D { Position = At(180, 5.2f, 5.5f), LightColor = new Color("FFC98A"), LightEnergy = 6f, OmniRange = 9f });
        level.AddChild(water);
        // The dry bed: smooth stones along its banks
        var pebble = Organic.Rock();
        for (int i = 0; i < 26; i++)
        {
            float along = i / 2 / 12f * 10.4f, side = i % 2 == 0 ? 1 : -1, size = 0.2f + 0.12f * Mathf.Abs(Mathf.Sin(i * 2.7f));
            float bank = water.Banks[Mathf.Clamp(Mathf.RoundToInt(along), 0, 11)] + 0.25f;
            var stone = Organic.Add(level, new SphereMesh { Radius = size, Height = size * 1.3f, RadialSegments = 9, Rings = 5 }, pebble, At(180, 8.6f - along) + new Vector3(side * bank, 0.04f, 0));
            stone.Scale = new Vector3(1.3f, 0.8f, 1);
        }
    }

    /// <summary>A stone for each forest the fairies have not reached, its painting still dark.</summary>
    private static void BuildForestsToCome(Node level)
    {
        var stone = Organic.Paint("5C5258", "6C6268");
        foreach (var (figure, angle) in new[] { ("orchid", 215f), ("ipe", 233f), ("lily", 150f), ("marsh", 325f) })
        {
            var at = At(angle, 9.6f);
            var slab = Organic.Add(level, Organic.Shell(3.2f, y => 1.1f * Mathf.Sqrt(Mathf.Max(0.02f, 1 - Mathf.Pow(y / 3.2f, 4))), 0.06f, angle), stone, at, Inward(angle));
            slab.Scale = new Vector3(1, 1, 0.3f);
            Blocks.Solid(level, "RootStele" + figure, at + Vector3.Up * 1.6f, new CylinderShape3D { Radius = 0.75f, Height = 3.2f });
            RockArt.Paint(level, figure, At(angle, 9.15f, 1.8f), Inward(angle), 1.5f, new Color("2E262C"));
        }
    }
}
