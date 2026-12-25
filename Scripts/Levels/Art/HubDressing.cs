using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// The art of the Mother Tree clearing, at insect scale. Collision of the floor, edge and puzzle
/// pieces stays in <see cref="Forest"/>; only what players are meant to climb is solidified here.
/// Tall growth stays near the edges so players and puzzle objects are always readable.
/// </summary>
public static class HubDressing
{
    private const float HalfWidth = 20f;
    private const float South = 51f;
    private const float North = 11f;

    // What can be done in the hub, cut in flat stones beside each thing: picture, where, how big
    private static readonly (string Picture, Vector3 At, float Size)[] FloorCarvings =
    {
        ("swap", new(0, 0, 41.3f), 2.6f),
        // On both sides of the ring: the way down to the root hall opens between it and the tree
        ("gather", new(5.4f, 0, 17.6f), 3f), ("gather", new(-5.4f, 0, 17.6f), 3f),
        ("rope", new(11.4f, 0, 40), 2.4f),
        ("throw", new(-12, 0, 37), 2.6f),
    };

    public static void Build(Node level, ForestKit kit, Vector3 treeAt)
    {
        // A fixed seed: every peer builds the same forest
        var random = new RandomNumberGenerator { Seed = 11 };
        kit.Place(level, "ground_square", new Vector3(0, 0, (North + South) / 2)).Name = "HubGround";
        var tree = kit.Place(level, "colossus", treeAt);
        ForestKit.Solidify(tree);
        Carving.OnWall(level, tree, "sprout", treeAt + new Vector3(0, 3.6f, 4.5f), 3f, 4f);
        foreach (var (picture, at, size) in FloorCarvings) Carving.OnFloor(level, picture, at, size);

        // Rock faces over the north wall, on each side of the way out to Level 1
        foreach (float side in new[] { -1f, 1f })
        {
            var cliff = kit.Place(level, "cliff", new Vector3(side * 11.5f, 0, North + 1f));
            Carving.OnWall(level, cliff, "mandacaru", new Vector3(side * 6.5f, 4.6f, North + 1.3f), 5f, 2f);
            for (float x = 4f; x < 20f; x += 3.5f)
                kit.Place(level, "rock", new Vector3(side * x, 11.6f, North + 0.3f),
                    random.RandfRange(0, Mathf.Tau), random.RandfRange(1.5f, 2.8f));
        }

        // The edge of the clearing: a thicket of giant grass, then the feet of other trees
        foreach (float side in new[] { -1f, 1f })
            for (float z = North + 2; z < South + 4; z += 3f)
                Edge(level, kit, random, new Vector3(side * (HalfWidth + 1.5f), 0, z), new Vector3(side, 0, 0));
        for (float x = -HalfWidth; x <= HalfWidth; x += 3f)
            Edge(level, kit, random, new Vector3(x, 0, South + 2f), Vector3.Back);

        Floor(level, kit, random, treeAt);
        Landmarks(level, kit, random);

        Atmosphere.Magic(level, treeAt + new Vector3(0, 4, 0), new Vector3(16, 4, 17), 140);
        Atmosphere.Mist(level, new Vector3(0, 0.8f, (North + South) / 2), new Vector3(18, 0.3f, 18), 36);
        level.AddChild(new OmniLight3D
        {
            Position = treeAt + new Vector3(0, 3f, 7f),
            LightColor = new Color("FFD36B"), LightEnergy = 1.6f, OmniRange = 12f,
        });
    }

    private static void Edge(Node level, ForestKit kit, RandomNumberGenerator random, Vector3 at, Vector3 outward)
    {
        float Turn() => random.RandfRange(0, Mathf.Tau);
        kit.Place(level, "moss", at, Turn(), random.RandfRange(3f, 5f));
        kit.Place(level, "blade_clump", at + outward * random.RandfRange(0f, 1.5f), Turn(), random.RandfRange(5f, 9f));
        kit.Place(level, "blade_clump", at + outward * random.RandfRange(2f, 5f), Turn(), random.RandfRange(7f, 12f));
        if (random.Randf() < 0.45f)
            kit.Place(level, "dead_tree", at + outward * random.RandfRange(7f, 12f), Turn(), random.RandfRange(4f, 6.5f));
        if (random.Randf() < 0.15f)
            kit.Place(level, "mandacaru", at + outward * random.RandfRange(2f, 4f), Turn(), random.RandfRange(3f, 4.5f));
    }

    /// <summary>Small things on the open ground: nothing here is tall enough to hide anyone.</summary>
    private static void Floor(Node level, ForestKit kit, RandomNumberGenerator random, Vector3 treeAt)
    {
        Vector3? Spot(float height)
        {
            var at = new Vector3(random.RandfRange(-19f, 19f), height, random.RandfRange(North + 2, South - 1));
            foreach (var (_, carving, size) in FloorCarvings)
                if (new Vector2(at.X - carving.X, at.Z - carving.Z).Length() < size * 0.75f) return null;
            return new Vector2(at.X - treeAt.X, at.Z - treeAt.Z).Length() < 8f || RootPassage.Near(at.X, at.Z, 1.2f) || Mathf.Abs(at.X) < 2.6f && at.Z is > 14 and < 21 ? null : at;
        }
        void Spread(string model, int count, float height, float small, float big)
        {
            for (int i = 0; i < count; i++)
                if (Spot(height) is { } at)
                    kit.Place(level, model, at, random.RandfRange(0, Mathf.Tau), random.RandfRange(small, big));
        }
        Spread("grass_tuft", 260, 0, 0.6f, 1.4f);
        Spread("fallen_leaf", 22, 0.02f, 2f, 4.5f);
        Spread("rock", 18, -0.05f, 0.2f, 0.45f);
        Spread("dewdrop", 16, 0, 0.18f, 0.45f);
    }

    /// <summary>Mushrooms to climb and blossoms overhead, in the corners no puzzle uses.</summary>
    private static void Landmarks(Node level, ForestKit kit, RandomNumberGenerator random)
    {
        foreach (var (x, z, size) in new[]
        {
            (-16.5f, 20f, 5f), (-14f, 17f, 2.2f), (16f, 19f, 4f), (17.5f, 24f, 6f), (-16f, 48f, 3.5f), (14.5f, 48f, 5f),
        })
            ForestKit.Solidify(kit.Place(level, "mushroom", new Vector3(x, 0, z), random.RandfRange(0, Mathf.Tau), size));
        foreach (var (x, z, size) in new[]
        {
            (-18f, 28f, 12f), (-17f, 33f, 8f), (17.5f, 31f, 11f), (-9f, 49f, 9f), (7f, 49.5f, 12f), (13f, 15f, 10f),
        })
            kit.Place(level, "flower", new Vector3(x, 0, z), random.RandfRange(0, Mathf.Tau), size);
    }
}
