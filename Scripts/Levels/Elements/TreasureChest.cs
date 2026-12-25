using Godot;
using System.Linq;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A chest with a collectible coin. Its gold light draws the eye; the first fairy to touch it opens
/// it for the group. The host decides and replicates <see cref="Opened"/>. Origin at floor level.
/// Those off the trail hold an ancient seed and a piece of the old painting instead (<see cref="Relic"/>),
/// and may stay out of sight until found (<see cref="Veiled"/>).
/// </summary>
public partial class TreasureChest : Area3D, IHostSimulated, IKept
{
    /// <summary>Raised on every peer when the chest opens.</summary>
    public event System.Action OpenedNow;

    public bool Simulate { get; set; }

    /// <summary>Holds an ancient seed and a piece of the old painting, not a coin.</summary>
    [Export] public bool Relic { get; set; }
    /// <summary>The figure on its piece of the painting (see <see cref="RockArt"/>).</summary>
    [Export] public string Painting { get; set; } = "deer";
    /// <summary>What must be active to unveil it (a jar to break). Without one, Irupe's light does.</summary>
    [Export] public NodePath Key { get; set; } = "";

    private bool _veiled;
    private CollisionShape3D _solid;

    /// <summary>Not there yet for the players: unseen, not solid, and it does not open.</summary>
    [Export]
    public bool Veiled
    {
        get => _veiled;
        set
        {
            if (_veiled == value) return;
            _veiled = value;
            if (_solid == null) return;
            ShowVeil();
            if (!value) GD.Print($"{Name} found");
        }
    }

    /// <summary>Host: the light touched it.</summary>
    public void Light()
    {
        if (Key.IsEmpty) Veiled = false;
    }

    private void ShowVeil()
    {
        Visible = !_veiled;
        _solid.SetDeferred(CollisionShape3D.PropertyName.Disabled, _veiled);
    }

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

    public int Kept
    {
        get => Opened ? 1 : 0;
        set
        {
            if (value == 0) return;
            Veiled = false;
            Opened = true;
        }
    }

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.4f, 2f, 2f) }, Position = new Vector3(0, 1, 0) });
        var solid = new StaticBody3D();
        _solid = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.3f, 0.85f, 0.85f) }, Position = new Vector3(0, 0.42f, 0) };
        solid.AddChild(_solid);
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
        if (Relic) BuildRelic();
        else _coin.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.35f, Height = 0.08f, RadialSegments = 16 },
            MaterialOverride = gold,
            Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
        });

        _glow = new OmniLight3D { LightColor = new Color("FFD36B"), LightEnergy = 2.5f, OmniRange = 7f, Position = new Vector3(0, 1.2f, 0.6f) };
        AddChild(_glow);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Opened", ":Veiled"));
        ShowVeil();
        if (_opened) Reveal();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Simulate) return;
        if (_veiled && GetNodeOrNull(Key) is ITrigger { IsActive: true }) Veiled = false;
        if (!_veiled && !_opened && GetOverlappingBodies().Any(b => b is FairyCharacter)) Opened = true;
    }

    public override void _Process(double delta)
    {
        if (_coin.Visible) _coin.RotateY((float)delta * 4f);
    }

    /// <summary>A fat striped seed, and a broken slab with a red figure on it.</summary>
    private void BuildRelic()
    {
        var husk = new StandardMaterial3D { AlbedoColor = new Color("9BD26B"), EmissionEnabled = true, Emission = new Color("5FA63A"), EmissionEnergyMultiplier = 0.7f };
        _coin.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.26f, Height = 0.8f, RadialSegments = 10, Rings = 6 }, MaterialOverride = husk, Position = new Vector3(-0.45f, 0, 0), Rotation = new Vector3(0, 0, 0.3f) });
        Box(_coin, new Vector3(0.75f, 0.65f, 0.1f), new Vector3(0.4f, 0, 0), new StandardMaterial3D { AlbedoColor = new Color("C98658") });
        foreach (float side in new[] { 0f, Mathf.Pi })
            RockArt.Paint(_coin, Painting, new Vector3(0.4f, 0, side == 0 ? 0.06f : -0.06f), side, 0.6f, RockArt.Ochre);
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
