using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A chest (or collectible) that is invisible until the Lantern fairy lights it, and then stays for
/// good. The host decides and replicates it. Origin at floor level.
/// </summary>
public partial class LightChest : Node3D
{
    private bool _found;
    private Node3D _visual;

    [Export]
    public bool Found
    {
        get => _found;
        set
        {
            if (_found || !value) return;
            _found = true;
            if (_visual != null) _visual.Visible = true;
            GD.Print($"{Name} found");
        }
    }

    public override void _Ready()
    {
        _visual = new Node3D { Visible = _found };
        AddChild(_visual);
        Box(new Vector3(0.9f, 0.5f, 0.6f), new Vector3(0, 0.25f, 0), new Color(0.45f, 0.28f, 0.14f));
        Box(new Vector3(0.95f, 0.2f, 0.65f), new Vector3(0, 0.6f, 0), new Color(0.55f, 0.36f, 0.18f));
        Box(new Vector3(0.18f, 0.22f, 0.08f), new Vector3(0, 0.45f, 0.33f), new Color(1f, 0.82f, 0.2f));
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Found"));
    }

    private void Box(Vector3 size, Vector3 at, Color color) => _visual.AddChild(new MeshInstance3D
    {
        Mesh = new BoxMesh { Size = size },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = color },
        Position = at,
    });
}
