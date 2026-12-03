using Godot;

namespace CoopWalk.Levels;

/// <summary>
/// Playground for every Heavy mechanic, built in code. Seen from the spawn (looking north, -Z):
/// cling stations on the west side, throwing in the middle, ropes on the east side.
/// Falling into a pit respawns the fairy; restart the session to repair jars.
/// </summary>
public partial class HeavyLab : CodeLevel
{
    private StandardMaterial3D _wall;
    private StandardMaterial3D _block;

    public override void _Ready()
    {
        DisplayName = "Heavy lab";
        Tagline = "cling, pull, throw";
        BuildSky();
        AddChild(new Marker3D { Name = "Spawn", Position = new Vector3(0, 0.2f, 15) });

        GroundMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.55f, 0.4f) };
        _wall = new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.65f, 0.6f) };
        _block = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.45f, 0.55f) };

        BuildFloor();
        BuildClingStations();
        BuildThrowStations();
        BuildRopeStations();
    }

    /// <summary>The floor in pieces, leaving a pit on the cling side and one beyond the throw range.</summary>
    private void BuildFloor()
    {
        Floor("FloorMid", -10, 10, -20, 22);
        Floor("FloorMidFar", -10, 10, -34, -26);
        Floor("FloorWestNear", -32, -10, 0, 22);
        Floor("FloorWestFar", -32, -10, -34, -8);
        Floor("FloorEast", 10, 32, -34, 22);
    }

    private void BuildClingStations()
    {
        // Marked patches with plain wall between them: she cannot creep across the gap
        Cling("PatchA", new Vector3(-26, 0, 12), 3, 5);
        Box("PlainWall", new Vector3(-23.5f, 2.5f, 12), new Vector3(2, 5, 0.5f), _wall);
        Cling("PatchB", new Vector3(-21, 0, 12), 3, 5);
        Sign("1. Climb. The plain wall does not hold", new Vector3(-23.5f, 6, 12));

        // A long marked wall beside a pit: creep sideways to the other side
        AddChild(new ClingSurface
        {
            Name = "PitWall",
            Position = new Vector3(-27, 0, -4),
            RotationDegrees = new Vector3(0, 90, 0),
            Size = new Vector3(14, 6, 0.5f),
        });
        Sign("2. Creep along the wall over the pit", new Vector3(-24, 2.8f, 1.5f));

        // The ledge is out of reach from the ground: land on a clinging Heavy to recharge
        Cling("RelayWall", new Vector3(-20, 0, -20), 4, 9);
        Box("RelayLedge", new Vector3(-14, 5.5f, -20), new Vector3(4, 11, 4), _block);
        Sign("3. Cling high, let Small land on you,\nthen fly to the 11 m ledge", new Vector3(-17, 3, -15));
    }

    private void BuildThrowStations()
    {
        // Range lanes: the throw line is at z = 6, with a stone behind each jar's lane
        int[] distances = { 5, 8, 11, 14 };
        for (int i = 0; i < distances.Length; i++)
        {
            float x = -7 + i * 3;
            Stone($"RangeStone{i}", new Vector3(x, 0.6f, 7.5f));
            Jar($"RangeJar{i}", new Vector3(x, 0, 6 - distances[i]));
            Sign($"{distances[i]} m", new Vector3(x, 1.8f, 6 - distances[i]));
        }
        Sign("4. Charge by distance", new Vector3(-2.5f, 3, 6));

        // Over a low wall, and up onto a block
        Stone("ArcStone", new Vector3(5, 0.6f, 7.5f));
        Box("ArcWall", new Vector3(5, 0.75f, 2.5f), new Vector3(2.4f, 1.5f, 0.4f), _wall);
        Jar("ArcJar", new Vector3(5, 0, 0));
        Sign("5. Over the wall", new Vector3(5, 2.6f, 2.5f));
        Stone("HighStone", new Vector3(8.5f, 0.6f, 7.5f));
        Box("HighBlock", new Vector3(8.5f, 0.75f, 0), new Vector3(2, 1.5f, 2), _block);
        Jar("HighJar", new Vector3(8.5f, 1.5f, 0));
        Sign("6. Up high", new Vector3(8.5f, 3.4f, 0));

        AddChild(new HeavyObject { Name = "Boulder", DisplayName = "Boulder", Weight = 4, Size = 1.8f, Position = new Vector3(-7, 0.9f, 15) });
        Sign("7. Needs a helper, so it cannot be thrown", new Vector3(-7, 2.8f, 15));

        // A gate that only opens once both jars are broken
        Stone("GateStoneA", new Vector3(-4, 0.6f, -10));
        Stone("GateStoneB", new Vector3(4, 0.6f, -10));
        Jar("GateJarA", new Vector3(-5, 0, -13));
        Jar("GateJarB", new Vector3(5, 0, -13));
        Box("GateWallL", new Vector3(-6, 2, -15), new Vector3(8, 4, 0.5f), _wall);
        Box("GateWallR", new Vector3(6, 2, -15), new Vector3(8, 4, 0.5f), _wall);
        Gate("JarGate", new Vector3(0, 0, -15), "../GateJarA", "../GateJarB");
        Sign("8. Break both jars to open the gate", new Vector3(0, 4.8f, -15));

        // Across the pit: only a throw reaches the jar from this side
        Jar("PitJar", new Vector3(0, 0, -27));
        Sign("9. Throw Small across the pit", new Vector3(0, 2.8f, -19));
    }

    private void BuildRopeStations()
    {
        // Rope next to its gate: pass during the short time it takes to rise
        Rope("RopeNear", new Vector3(15, 0, 12));
        GatedAlcove("Near", new Vector3(20, 0, 12), "../RopeNear");
        Sign("10. Pull, then slip through as it rises", new Vector3(17, 5.2f, 12));

        // Rope far from its gate: someone else has to go through
        Rope("RopeFar", new Vector3(13, 0, 0));
        GatedAlcove("Far", new Vector3(26, 0, 0), "../RopeFar");
        Sign("11. Too far to do alone: hold it for a friend", new Vector3(18, 3, 0));

        // The gate needs the rope and a plate at the same time
        Rope("RopeBoth", new Vector3(14, 0, -14));
        AddChild(new PressurePlate { Name = "RopePlate", Position = new Vector3(14, 0, -8) });
        GatedAlcove("Both", new Vector3(22, 0, -11), "../RopeBoth", "../RopePlate");
        Sign("12. Rope and plate together", new Vector3(18, 5.2f, -11));
    }

    /// <summary>A walled nook closed by a gate on its west side.</summary>
    private void GatedAlcove(string name, Vector3 at, params string[] triggers)
    {
        Box($"{name}North", at + new Vector3(2, 2, -2), new Vector3(4, 4, 0.5f), _wall);
        Box($"{name}South", at + new Vector3(2, 2, 2), new Vector3(4, 4, 0.5f), _wall);
        Box($"{name}Back", at + new Vector3(4, 2, 0), new Vector3(0.5f, 4, 4.5f), _wall);
        Box($"{name}Roof", at + new Vector3(2, 4.2f, 0), new Vector3(4.5f, 0.4f, 4.5f), _wall);
        Gate($"{name}Gate", at, new Vector3(0.5f, 4, 3.5f), triggers);
    }

    private void Gate(string name, Vector3 at, params string[] triggers) => Gate(name, at, new Vector3(4, 4, 0.5f), triggers);

    private void Gate(string name, Vector3 at, Vector3 size, string[] triggers)
    {
        var paths = new Godot.Collections.Array<NodePath>();
        foreach (var trigger in triggers) paths.Add(new NodePath(trigger));
        AddChild(new Door { Name = name, Position = at, Size = size, Triggers = paths });
    }

    private void Floor(string name, float west, float east, float north, float south) =>
        Box(name, new Vector3((west + east) / 2, -0.5f, (north + south) / 2), new Vector3(east - west, 1, south - north), GroundMaterial);

    private void Cling(string name, Vector3 at, float width, float height) =>
        AddChild(new ClingSurface { Name = name, Position = at, Size = new Vector3(width, height, 0.5f) });

    private void Rope(string name, Vector3 at) => AddChild(new PullRope { Name = name, Position = at });

    private void Jar(string name, Vector3 at) => AddChild(new Jar { Name = name, Position = at });

    private void Stone(string name, Vector3 at) =>
        AddChild(new HeavyObject { Name = name, DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = at });
}
