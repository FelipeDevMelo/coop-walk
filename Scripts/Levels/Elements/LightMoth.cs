using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A hazard drawn to the Lantern fairy's light: while she shines nearby it flies at her, and a
/// fairy it touches goes back to the checkpoint. In the dark it returns to its nest.
/// The host moves it and replicates the position.
/// </summary>
public partial class LightMoth : Node3D
{
    private const float Attraction = 12f;
    private const float Reach = 0.9f;

    [Export] public float Speed { get; set; } = 3.5f;
    /// <summary>It never chases a light farther than this from its nest: the walls of its cave.</summary>
    [Export] public float Den { get; set; } = 1000f;

    /// <summary>Nor one higher than this over its nest: the cave's roof.</summary>
    [Export] public float Roof { get; set; } = 1000f;

    /// <summary>A <see cref="NightFlower"/> it lives for: it only flies to that, by her light, and harms nobody.</summary>
    [Export] public NodePath Flower { get; set; } = "";

    private Vector3 _home;
    private NightFlower _flower;

    public override void _Ready()
    {
        _home = Position;
        _flower = GetNodeOrNull<NightFlower>(Flower);
        var dark = new StandardMaterial3D
        {
            AlbedoColor = _flower == null ? new Color(0.25f, 0.1f, 0.35f) : new Color("E8D2A8"),
            EmissionEnabled = true,
            Emission = _flower == null ? new Color(0.5f, 0.1f, 0.4f) : new Color("8A6A40"),
        };
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f }, MaterialOverride = dark });
        foreach (float side in new[] { -1f, 1f })
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.7f, 0.05f, 0.45f) },
                MaterialOverride = dark,
                Position = new Vector3(side * 0.6f, 0.1f, 0),
                Rotation = new Vector3(0, 0, side * 0.4f),
            });
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":position"));
    }

    /// <summary>Host only. Returns true when it just caught the light's owner.</summary>
    public bool Hunt(Vector3 light, bool shining, float dt)
    {
        var nest = GetParent<Node3D>().ToGlobal(_home);
        if (_flower != null)
        {
            var bloom = _flower.GlobalPosition + Vector3.Up * 0.6f;
            bool calls = _flower.Calls && shining && bloom.DistanceTo(light) < NightFlower.LightReach;
            GlobalPosition = GlobalPosition.MoveToward(calls ? bloom : nest, Speed * dt);
            if (calls && GlobalPosition.IsEqualApprox(bloom)) _flower.Sip(dt);
            return false;
        }
        bool drawn = shining && GlobalPosition.DistanceTo(light) < Attraction && nest.DistanceTo(light) < Den && light.Y - nest.Y < Roof;
        var target = drawn ? light : nest;
        GlobalPosition = GlobalPosition.MoveToward(target, Speed * dt);
        if (!drawn || GlobalPosition.DistanceTo(light) > Reach) return false;
        Position = _home;
        return true;
    }
}
