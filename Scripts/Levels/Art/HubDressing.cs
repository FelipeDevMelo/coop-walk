using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// The art of the Mother Tree clearing. Visuals only: collision and puzzle pieces stay in
/// <see cref="Forest"/>. Anything big enough to walk into stands outside the invisible edge.
/// </summary>
public static class HubDressing
{
    private const float HalfWidth = 20f;
    private const float South = 51f;
    private const float North = 11f;

    public static void Build(Node level, ForestKit kit, Vector3 treeAt)
    {
        // A fixed seed: every peer builds the same forest
        var random = new RandomNumberGenerator { Seed = 11 };
        kit.Place(level, "ground_square", new Vector3(0, 0, (North + South) / 2));
        kit.Place(level, "mother_tree", treeAt);

        // Rock faces over the north wall, on each side of the way into the Caatinga
        foreach (float side in new[] { -1f, 1f })
        {
            kit.Place(level, "cliff", new Vector3(side * 11.5f, 0, North + 1f));
            for (float x = 4f; x < 20f; x += 3.5f)
                kit.Place(level, "rock", new Vector3(side * x, 11.6f, North + 0.3f),
                    random.RandfRange(0, Mathf.Tau), random.RandfRange(1f, 1.8f));
        }

        // Two staggered rows of trees, rocks and cactus close the west, east and south sides
        foreach (float side in new[] { -1f, 1f })
            for (float z = North + 1; z < South + 4; z += 3.2f)
                Edge(level, kit, random, new Vector3(side * (HalfWidth + 1.5f), 0, z), new Vector3(side, 0, 0));
        for (float x = -HalfWidth; x <= HalfWidth; x += 3.2f)
            Edge(level, kit, random, new Vector3(x, 0, South + 1.5f), Vector3.Back);

        // Low growth inside the clearing: nothing here is tall enough to need collision
        for (int i = 0; i < 520; i++)
        {
            var at = new Vector3(random.RandfRange(-19.5f, 19.5f), 0, random.RandfRange(North + 1, South - 0.5f));
            if (new Vector2(at.X - treeAt.X, at.Z - treeAt.Z).Length() < 4f) continue;
            kit.Place(level, "grass_tuft", at, random.RandfRange(0, Mathf.Tau), random.RandfRange(0.6f, 1.3f));
        }
        for (int i = 0; i < 30; i++)
        {
            var at = new Vector3(random.RandfRange(-19f, 19f), -0.05f, random.RandfRange(North + 2, South - 1));
            kit.Place(level, "rock", at, random.RandfRange(0, Mathf.Tau), random.RandfRange(0.12f, 0.3f));
        }

        Atmosphere.Magic(level, treeAt + new Vector3(0, 3, 0), new Vector3(15, 3, 16), 110);
        Atmosphere.Mist(level, new Vector3(0, 0.7f, (North + South) / 2), new Vector3(18, 0.25f, 18), 40);
        level.AddChild(new OmniLight3D
        {
            Position = treeAt + new Vector3(0, 2.5f, 4.5f),
            LightColor = new Color("FFD36B"),
            LightEnergy = 1.4f,
            OmniRange = 9f,
        });
    }

    private static void Edge(Node level, ForestKit kit, RandomNumberGenerator random, Vector3 at, Vector3 outward)
    {
        kit.Place(level, "rock", at, random.RandfRange(0, Mathf.Tau), random.RandfRange(1.2f, 2.2f));
        kit.Place(level, "dead_tree", at + outward * random.RandfRange(1f, 2.5f),
            random.RandfRange(0, Mathf.Tau), random.RandfRange(1.2f, 1.9f));
        kit.Place(level, "dead_tree", at + outward * random.RandfRange(5f, 9f),
            random.RandfRange(0, Mathf.Tau), random.RandfRange(1.8f, 2.8f));
        if (random.Randf() < 0.3f)
            kit.Place(level, "mandacaru", at - outward * 0.2f, random.RandfRange(0, Mathf.Tau), random.RandfRange(1f, 1.5f));
    }
}
