using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The upper room of the <see cref="PaintedCave"/>, inside a hill over it that has no door: the way in is a
/// chimney in the cave's roof, where an old mandacaru grows toward the light. A flyer gets up there from
/// Jaru's head while she clings to it, so the group that finds the cave first sees it and comes back. In
/// Irupe's light the walls tell how that is done and where it helps again: the <see cref="Spring"/>.
/// </summary>
public static class CaveLoft
{
    private const float Up = 7.8f; // from the cave's floor, the same climb as the spring's ring
    private const float Hole = 2.2f, HillRadius = 6.3f, HillTall = 5f;

    private static readonly Vector3 Middle = PaintedCave.Middle + Vector3.Up * Up, Hill = Middle + new Vector3(0, 0, 1.1f);
    /// <summary>The ground is level under the hill.</summary>
    public static readonly Vector2 Center = new(Hill.X, Hill.Z);

    /// <summary>Whether the cave's shell is left out here, for the chimney (height over its floor).</summary>
    public static bool Opens(float y) => y > 5.2f;

    /// <summary>The terrain's quads left out so the chimney can pass.</summary>
    public static bool Cuts(int gx, int gz) => gx is >= -48 and < -42 && gz is >= -98 and < -92;

    public static void Build(Node level)
    {
        var rock = Organic.Rock();
        PaintedCave.Shaped(level, "LoftChimney", Organic.Shell(Up - 5f, _ => Hole + 0.2f, 0.1f, 5f, (_, _) => false), rock, PaintedCave.Middle + Vector3.Up * 5f);
        PaintedCave.Shaped(level, "LoftFloor", Floor(), Organic.Clay(), Vector3.Zero);
        const float sunk = 1f;
        PaintedCave.Shaped(level, "LoftHill", Organic.Shell(HillTall + sunk, y => HillRadius * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(y / (HillTall + sunk), 2.8f))), 0.2f, 9f, (_, _) => false), rock, Hill + Vector3.Down * sunk);

        // The mandacaru: spiny as far as Jaru needs, its bare old trunk going on up into the room
        var skin = Organic.Paint("4C5A30", "6F8F3F");
        level.AddChild(new ClingSurface { Name = "CaveSpines", Position = PaintedCave.Middle + new Vector3(-1.45f, 0, 0), Rotation = new Vector3(0, Mathf.Pi / 2, 0), Size = new Vector3(1.7f, 4.6f, 0.7f) });
        var trunk = PaintedCave.Middle + new Vector3(-1.75f, 0, 0);
        const float tall = Up + 2.2f;
        Blocks.Solid(level, "CaveTrunk", trunk + Vector3.Up * tall / 2, new CylinderShape3D { Radius = 0.45f, Height = tall });
        level.AddChild(new MeshInstance3D { Position = trunk + Vector3.Up * tall / 2, Mesh = Colossus.Ribbed(0.55f, 0.45f, tall), MaterialOverride = skin });
        Organic.Add(level, Organic.Shell(0.4f, y => 0.44f * Mathf.Sqrt(Mathf.Max(0, 1 - y * y / 0.16f)), 0.02f, 1f), skin, trunk + Vector3.Up * (tall - 0.02f));
        foreach (float side in new[] { -1f, 1f })
            Organic.Add(level, Organic.Limb(new Vector3[] { new(0, Up + 0.9f, side * 0.3f), new(-0.1f, Up + 1f, side * 1f), new(-0.1f, Up + 1.7f, side * 1.25f), new(0, Up + 2.6f + side * 0.3f, side * 1.3f) }, 0.28f, 0.2f, side, 10), skin, trunk);

        // The story, left to right from where one lands
        foreach (var (name, painting, angle) in new[] { ("LoftSpring", "spring", 0.75f), ("LoftClimb", "climb", Mathf.Pi / 2), ("LoftFruit", "sun", 2.4f) })
        {
            var way = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            level.AddChild(new LightClue { Name = name, Painting = painting, Width = 2.5f, Position = Hill + way * (HillRadius - 1.35f) + Vector3.Up * 1.9f, Rotation = new Vector3(0, Mathf.Atan2(-way.X, -way.Z), 0) });
        }
        level.AddChild(new TreasureChest { Name = "LoftChest", Position = Middle + new Vector3(3.9f, 0, -0.4f), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) });
        // Its light falls down the chimney
        level.AddChild(new OmniLight3D { Position = Middle + new Vector3(0.6f, 2.2f, 0), LightColor = new Color("FFD9A0"), LightEnergy = 9f, OmniRange = 13f });
        level.AddChild(new OmniLight3D { Position = PaintedCave.Middle + new Vector3(0.7f, 4.6f, 0), LightColor = new Color("FFD9A0"), LightEnergy = 2.5f, OmniRange = 6f });
    }

    /// <summary>The floor around the chimney, out to under the hill's walls.</summary>
    private static ArrayMesh Floor()
    {
        const int around = 32, rows = 4;
        return Organic.Sheet(rows, around, (j, k) =>
        {
            float a = -Mathf.Tau * k / around;
            var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            return (Middle + way * Hole).Lerp(Hill + way * (HillRadius - 0.1f), 1 - j / (float)rows);
        }, (j, k) => 0.85f + 0.1f * Mathf.Sin(j * 2 + k * 1.3f));
    }
}
