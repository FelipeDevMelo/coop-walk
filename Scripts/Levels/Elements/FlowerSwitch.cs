using Godot;
using CoopWalk.Levels.Art;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A caged flower behind a gap only the Small fairy fits through. She pollinates it by touching it,
/// and it stays pollinated. Each peer computes the state from replicated positions, like the plates.
/// </summary>
public partial class FlowerSwitch : Area3D, ITrigger
{
    public bool On { get; private set; }
    public bool IsActive => On;

    private StandardMaterial3D _mat;

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.7f } });
        _mat = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.3f, 0.5f) };
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.4f, Height = 0.8f }, MaterialOverride = _mat });
        var mark = WoodSign.Mark(FairyType.Small, 0.4f); // only she fits
        mark.Position = new Vector3(0, 0.9f, 0);
        AddChild(mark);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (On || !GetOverlappingBodies().Any(b => b is FairyCharacter { Fairy: FairyType.Small })) return;
        On = true;
        _mat.AlbedoColor = new Color(1f, 0.85f, 0.2f);
        _mat.EmissionEnabled = true;
        _mat.Emission = new Color(1f, 0.8f, 0.2f);
        GD.Print($"{Name} pollinated");
    }
}
