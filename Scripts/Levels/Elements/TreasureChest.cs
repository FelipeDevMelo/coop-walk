using Godot;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A chest with a collectible coin. Its gold light draws the eye; the first fairy to touch it opens
/// it for the group. The host decides and replicates <see cref="Opened"/>. Origin at floor level.
/// </summary>
public partial class TreasureChest : Area3D, IHostSimulated
{
    /// <summary>Raised on every peer when the chest opens.</summary>
    public event System.Action OpenedNow;

    public bool Simulate { get; set; }

    private bool _opened;
    private Node3D _lid;
    private Node3D _coin;
    private OmniLight3D _glow;

    [Export]
    public bool Opened
    {
        get => _opened;
        set
        {
            if (_opened || !value) return;
            _opened = true;
            GD.Print($"{Name} opened");
            if (_lid != null) Reveal();
            OpenedNow?.Invoke();
        }
    }

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.4f, 2f, 2f) }, Position = new Vector3(0, 1, 0) });
        var solid = new StaticBody3D();
        solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.3f, 0.85f, 0.85f) }, Position = new Vector3(0, 0.42f, 0) });
        AddChild(solid);

        var wood = new StandardMaterial3D { AlbedoColor = new Color("6B4530"), Roughness = 0.9f };
        var gold = new StandardMaterial3D
        {
            AlbedoColor = new Color("FFD36B"), Metallic = 0.6f, Roughness = 0.35f,
            EmissionEnabled = true, Emission = new Color("FFB833"), EmissionEnergyMultiplier = 0.6f,
        };
        Box(this, new Vector3(1.3f, 0.6f, 0.85f), new Vector3(0, 0.3f, 0), wood);
        foreach (float x in new[] { -0.5f, 0.5f }) Box(this, new Vector3(0.1f, 0.62f, 0.88f), new Vector3(x, 0.3f, 0), gold);
        _lid = new Node3D { Position = new Vector3(0, 0.6f, -0.42f) }; // hinge at the back
        AddChild(_lid);
        Box(_lid, new Vector3(1.35f, 0.3f, 0.88f), new Vector3(0, 0.15f, 0.42f), wood);
        Box(_lid, new Vector3(0.22f, 0.25f, 0.06f), new Vector3(0, 0.05f, 0.87f), gold);

        _coin = new Node3D { Position = new Vector3(0, 0.5f, 0), Visible = false };
        AddChild(_coin);
        _coin.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.35f, Height = 0.08f, RadialSegments = 16 },
            MaterialOverride = gold,
            Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
        });

        _glow = new OmniLight3D { LightColor = new Color("FFD36B"), LightEnergy = 2.5f, OmniRange = 7f, Position = new Vector3(0, 1.2f, 0.6f) };
        AddChild(_glow);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Opened"));
        if (_opened) Reveal();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Simulate && !_opened && GetOverlappingBodies().Any(b => b is FairyCharacter)) Opened = true;
    }

    public override void _Process(double delta)
    {
        if (_coin.Visible) _coin.RotateY((float)delta * 4f);
    }

    private void Reveal()
    {
        _coin.Visible = true;
        var tween = CreateTween();
        tween.TweenProperty(_lid, "rotation", new Vector3(-1.9f, 0, 0), 0.5).SetTrans(Tween.TransitionType.Back);
        tween.Parallel().TweenProperty(_coin, "position", new Vector3(0, 2.2f, 0), 0.9).SetTrans(Tween.TransitionType.Sine);
        tween.TweenInterval(1.2);
        tween.TweenProperty(_coin, "scale", Vector3.One * 0.01f, 0.4);
        tween.Parallel().TweenProperty(_glow, "light_energy", 0f, 1.0);
        tween.TweenCallback(Callable.From(() => _coin.Visible = false));
    }

    private static void Box(Node parent, Vector3 size, Vector3 at, Material material) =>
        parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = material, Position = at });
}
