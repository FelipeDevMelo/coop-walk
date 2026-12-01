using Godot;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A flower that only pollinators can trigger: it turns on while Small's active swarm touches it.
/// Each peer computes the state from the replicated swarm, like the pressure plates.
/// </summary>
public partial class FlowerSwitch : Area3D, ITrigger
{
    public bool On { get; private set; }
    public bool IsActive => On;

    private StandardMaterial3D _mat;
    private Label3D _tag;

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.7f } });
        _mat = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.3f, 0.5f) };
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.4f, Height = 0.8f }, MaterialOverride = _mat });
        _tag = new Label3D
        {
            PixelSize = 0.01f,
            FontSize = 44,
            Position = new Vector3(0, 1.1f, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
        };
        AddChild(_tag);
    }

    public override void _Process(double delta)
    {
        On = GetOverlappingAreas().Any(a => a is Swarm { Active: true });
        _mat.AlbedoColor = On ? new Color(1f, 0.85f, 0.2f) : new Color(0.6f, 0.3f, 0.5f);
        _mat.EmissionEnabled = On;
        _mat.Emission = new Color(1f, 0.8f, 0.2f);
        _tag.Text = On ? "Pollinated!" : "Caged flower\n(Small's swarm)";
    }
}
