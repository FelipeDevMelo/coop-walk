using Godot;

namespace CoopWalk.Levels;

/// <summary>
/// Base for the one-fairy playgrounds: a floor from south (spawn) to north, optionally cut by a pit,
/// with numbered stations. Falling into a pit respawns the fairy.
/// </summary>
public partial class FairyLab : CodeLevel
{
    protected StandardMaterial3D Wall;
    protected StandardMaterial3D Block;

    protected void BuildBase(string name, string tagline, float pitNorth = 0, float pitSouth = 0)
    {
        DisplayName = name;
        Tagline = tagline;
        BuildSky();
        AddChild(new Marker3D { Name = "Spawn", Position = new Vector3(0, 0.2f, 14) });
        GroundMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.62f, 0.42f) };
        Wall = new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.65f, 0.6f) };
        Block = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.45f, 0.55f) };

        if (pitSouth > pitNorth)
        {
            Floor("FloorNear", pitSouth, 22);
            Floor("FloorFar", -34, pitNorth);
        }
        else Floor("Floor", -34, 22);
    }

    private void Floor(string name, float north, float south) =>
        Box(name, new Vector3(0, -0.5f, (north + south) / 2), new Vector3(44, 1, south - north), GroundMaterial);

    protected void Gate(string name, Vector3 at, string trigger)
    {
        AddChild(new Door
        {
            Name = name,
            Position = at,
            Size = new Vector3(3, 3, 0.4f),
            Triggers = new Godot.Collections.Array<NodePath> { new NodePath(trigger) },
        });
    }
}
