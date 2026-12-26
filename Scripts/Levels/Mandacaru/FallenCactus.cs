using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// A detour past the gate: a giant mandacaru that fell across the palisade, hollow, lying north to south. Its
/// south end is shut by a lid that opens from inside only, so it is no way around the gate. In the dark a night
/// flower grows in a hollow arm where only Sumare fits, and it opens only in Irupe's light, which wakes a moth:
/// Sumare gets there first, then Irupe shines for a moment. The flower frees the lid, and Jaru pulls it down by a root.
/// </summary>
public static class FallenCactus
{
    public const float X = -64, North = -223, South = -187;
    public const float Ground = Terrain.FarShelf + Terrain.PlateauHeight;
    /// <summary>Half of what it takes out of the palisade, and how high that reaches.</summary>
    public const float GapHalf = 3.2f, GapTall = 5.3f;

    private const float Half = 2.2f, Tall = 4.3f;                      // the room inside, as solid
    private const float Inner = 2.75f, Outer = 3.25f, Axis = 2.05f;    // the trunk as seen
    private const float ArmZ = -213;

    public static readonly Vector3 Burrow = At(-Half - 1.55f, ArmZ), Rope = At(0.4f, -191.5f), Moth = At(0, -206.5f, 3.2f);

    /// <summary>A spot in the tunnel: metres east of its middle line, and z.</summary>
    public static Vector3 At(float side, float z, float y = 0) => new(X + side, Ground + y, z);

    /// <summary>How far a spot is from the trunk's middle line.</summary>
    public static float Away(float x, float z) => new Vector2(x - X, z - Mathf.Clamp(z, North - 4, South + 4)).Length();

    public static void Build(Node level, ForestKit kit)
    {
        BuildBody(level);
        BuildLook(level);

        level.AddChild(new LightClue { Name = "FallenMoon", Painting = "moon", Width = 1.3f, Position = At(-Half - 0.05f, ArmZ, 2.35f), Rotation = new Vector3(0, Mathf.Pi / 2, 0) });
        level.AddChild(new FlowerSwitch { Name = "FallenFlower", Light = "../FallenMoon", Position = Burrow + Vector3.Up * 0.6f });
        level.AddChild(new LightMoth { Name = "FallenMoth", Den = 14f, Speed = 2.4f, Position = Moth });
        level.AddChild(new TreasureChest { Name = "FallenChest", Relic = true, Painting = "cactus", Veiled = true, Position = At(1.55f, -197), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) });
        level.AddChild(new PullRope { Name = "FallenRope", Height = 3f, Travel = 1.1f, Position = Rope });
        level.AddChild(new CactusLid { Name = "FallenLid", Size = new Vector3(Half * 2, Tall, 0.8f), StaysOpen = true, Triggers = new() { "../FallenFlower", "../FallenRope" }, Position = At(0, South - 0.5f) });

        Blocks.Beacon(level, At(4.6f, North - 2.5f), 3f);
        Blocks.Beacon(level, Terrain.On(-29, -222.5f), 3f);
        Blocks.Beacon(level, At(5f, South + 3), 3f);
        // Just enough to walk by; the rest is Irupe's
        foreach (var (z, energy) in new[] { (North + 1.5f, 6f), (ArmZ + 0.5f, 5f), (-202f, 2.5f), (-191.5f, 6f) })
            level.AddChild(new OmniLight3D { Position = At(0.8f, z, 3.2f), LightColor = new Color("BFE6A8"), LightEnergy = energy, OmniRange = 8.5f });
        // Moonlight on both ends, to be found by
        foreach (var (side, z) in new[] { (7f, North - 6), (8f, South + 6) })
            level.AddChild(new OmniLight3D { Position = At(side, z, 7), LightColor = new Color("E4D8FF"), LightEnergy = 8f, OmniRange = 22f });
        var random = new RandomNumberGenerator { Seed = 47 };
        for (int i = 0; i < 30; i++)
        {
            float z = random.RandfRange(North - 3, South + 3), side = (i % 2 == 0 ? 1 : -1) * random.RandfRange(4.2f, 8f);
            if (Mathf.Abs(z - Terrain.PalisadeZ) < 2 || side < 0 && Mathf.Abs(z - ArmZ) < 4) continue;
            kit.Place(level, i % 4 == 0 ? "rock" : "grass_tuft", Terrain.On(X + side, z), i, random.RandfRange(0.7f, 1.6f));
        }
    }

    private static void BuildBody(Node level)
    {
        const float thick = 1f, side = Half + thick / 2, wall = Tall + 0.6f;
        void Wall(string name, float at, float from, float to, float low = -1) =>
            Blocks.Solid(level, name, At(at, (from + to) / 2, (wall + low) / 2), new Vector3(thick, wall - low, to - from));
        Wall("FallenEast", side, North, South);
        Wall("FallenWestA", -side, North, ArmZ - 1.5f);
        Wall("FallenWestB", -side, ArmZ + 1.5f, South);
        Wall("FallenOverArm", -side, ArmZ - 1.5f, ArmZ + 1.5f, 2.1f);
        Blocks.Solid(level, "FallenRoof", At(0, (North + South) / 2, Tall + 0.4f), new Vector3((Half + thick) * 2, 0.8f, South - North));
        // The trunk is round: its upper corners are solid too, or the camera would look out through them
        const float reach = (South - North) / 2;
        foreach (float way in new[] { -1f, 1f })
            Blocks.Solid(level, way < 0 ? "FallenCornerWest" : "FallenCornerEast", At(0, (North + South) / 2), new ConvexPolygonShape3D
            {
                Points = new Vector3[]
                {
                    new(way * 2.5f, 3.05f, -reach), new(way * 1f, 4.55f, -reach), new(way * 2.5f, 4.55f, -reach),
                    new(way * 2.5f, 3.05f, reach), new(way * 1f, 4.55f, reach), new(way * 2.5f, 4.55f, reach),
                },
            });
        Blocks.Den(level, "FallenArm", Burrow);
    }

    private static void BuildLook(Node level)
    {
        var skin = Organic.Paint("8A7E54", "6F8F3F");
        var flesh = Organic.Paint("B09468", "B09468");
        const float length = South - North;
        var along = new Vector3(Mathf.Pi / 2, 0, 0); // up becomes south
        level.AddChild(new MeshInstance3D { Position = At(0, (North + South) / 2, Axis), Rotation = along, Mesh = Colossus.Ribbed(Outer, Outer, length), MaterialOverride = skin });
        // The inside, open at the ends and where the arm begins (angle: 0 east, a quarter turn down)
        var inside = Organic.Shell(length, _ => Inner, 0.07f, 3f, (y, a) => Mathf.Abs(North + y - ArmZ) < 0.95f && a is > 2.25f and < 2.95f);
        Organic.Add(level, inside, flesh, At(0, North, Axis)).Rotation = along;
        foreach (float z in new[] { North, South })
        {
            var ring = Organic.Add(level, new TorusMesh { InnerRadius = Inner - 0.2f, OuterRadius = Outer + 0.12f, Rings = 30, RingSegments = 8 }, flesh, At(0, z, Axis));
            ring.Rotation = along;
        }

        // The hollow arm, lying half on the ground, its room drawn inside; and two that broke pointing up
        Organic.Add(level, Organic.Shell(2.9f, y => 2.05f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(y / 2.9f, 2.6f))), 0.08f, 7f,
            (y, a) => Mathf.Abs(Mathf.Wrap(a, -Mathf.Pi, Mathf.Pi)) < 0.62f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(y / (Blocks.DenGap + 0.15f), 3)))), flesh, Burrow);
        var foot = At(0, 0);
        void Arm(float from, float to, float seed, params Vector3[] points) => Organic.Add(level, Organic.Limb(points, from, to, seed, 14, 3), skin, foot);
        Arm(2.5f, 1.5f, 1, new(-2.6f, 1.4f, ArmZ), new(-4.2f, 1.5f, ArmZ), new(-6f, 1.7f, ArmZ + 0.4f), new(-7.6f, 2.6f, ArmZ + 1.6f), new(-8f, 4.4f, ArmZ + 2.4f), new(-8f, 6f, ArmZ + 2.6f), new(-8f, 6.4f, ArmZ + 2.6f));
        Arm(1.2f, 0.5f, 2, new(1.8f, 3.6f, -197), new(3.4f, 4.6f, -197.4f), new(4.6f, 6f, -197.4f), new(4.8f, 8.2f, -196.8f), new(4.7f, 9.4f, -196.6f));
        Arm(1f, 0.45f, 3, new(0, 4.4f, -217.5f), new(0.3f, 6f, -217.7f), new(-0.4f, 7.6f, -216.8f), new(-0.5f, 9.4f, -216.6f));

        // The thicket closes again over it
        var thorn = Organic.Paint("4A342E", "7A5F4C");
        for (int i = 0; i < 9; i++)
        {
            float x = -GapHalf + i * GapHalf / 4, lean = 1.6f * Mathf.Sin(i * 2.1f), top = 9.5f + Mathf.Sin(i * 1.7f);
            float root = Mathf.Max(3.6f, Axis + Mathf.Sqrt(Mathf.Max(0, Outer * Outer - x * x))); // on the trunk, not down into the room
            Organic.Add(level, Organic.Limb(new Vector3[] { new(x, root, 0), new(x + lean * 0.2f, 6f, 0.4f * Mathf.Sin(i)), new(x + lean * 0.6f, 8f, 0), new(x + lean, top, 0.3f) }, 0.62f, 0.03f, i, 7), thorn, At(0, Terrain.PalisadeZ));
        }

        var mark = WoodSign.Mark(FairyType.Small, 0.4f);
        mark.Position = At(-Half + 0.1f, ArmZ + 1.5f, 1.7f);
        mark.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
        level.AddChild(mark);
    }
}
