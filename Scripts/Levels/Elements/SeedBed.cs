using Godot;
using System.Linq;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A bed at the foot of the Mother Tree for the ancient seed of one chest off the trail
/// (<see cref="TreasureChest.Relic"/>), with a bare standing stone behind it. Once the chest is open the
/// bed glows, and any fairy stepping in plants the seed: its plant grows and the chest's piece of the old
/// painting takes its place on the stone. The host decides and replicates it. Origin at floor level, open side +Z.
/// </summary>
public partial class SeedBed : Area3D, IHostSimulated, ITrigger, IKept
{
    /// <summary>Raised on every peer when the seed is planted.</summary>
    public event System.Action PlantedSeed;

    public bool Simulate { get; set; }

    /// <summary>The chest that holds the seed.</summary>
    [Export] public NodePath Chest { get; set; } = "";
    /// <summary>The model that grows from the seed, and its size.</summary>
    [Export] public string Plant { get; set; } = "flower";
    [Export] public float PlantSize { get; set; } = 6f;
    public ForestKit Kit { get; set; }

    private const double GrowSeconds = 3;
    private static readonly Vector3 Stone = new(0, 0, -1.9f);

    private bool _planted;
    private TreasureChest _chest;
    private Node3D _plant, _painting;
    private OmniLight3D _beacon, _warmth; // while it waits for the seed, and once the seed grows

    [Export]
    public bool Planted
    {
        get => _planted;
        set
        {
            if (_planted || !value) return;
            _planted = true;
            GD.Print($"{Name} planted");
            if (_plant != null) Grow();
            PlantedSeed?.Invoke();
        }
    }

    public bool IsActive => _planted;

    /// <summary>The group carries this bed's seed.</summary>
    public bool Waiting => !_planted && _chest is { Opened: true };

    public int Kept { get => Planted ? 1 : 0; set => Planted = value != 0; }

    public override void _Ready()
    {
        _chest = GetNode<TreasureChest>(Chest);
        AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.3f, Height = 2f }, Position = Vector3.Up });

        var soil = Organic.Shell(0.22f, y => 1.45f - y * 1.6f, 0.12f, 1f);
        Organic.Add(this, soil, new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.2f, 0.12f) }, Vector3.Zero);
        Organic.Add(this, new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.2f, Height = 0.18f, RadialSegments = 14 },
            new StandardMaterial3D { AlbedoColor = new Color(0.26f, 0.16f, 0.1f) }, Vector3.Up * 0.1f);
        for (int i = 0; i < 7; i++)
        {
            var out_ = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 7 + 0.2f) * 1.5f;
            Kit.Place(this, "rock", out_ + Vector3.Down * 0.05f, i * 1.7f, 0.22f + 0.05f * (i % 3));
        }

        // Tall, thin and rounded, like the painted rocks of the caatinga
        var stone = Organic.Shell(3.6f, y => 1.3f * Mathf.Sqrt(Mathf.Max(0.02f, 1 - Mathf.Pow(y / 3.6f, 4))), 0.06f, 2f);
        var slab = Organic.Add(this, stone, new StandardMaterial3D { AlbedoColor = new Color("B98A63"), Roughness = 1 }, Stone);
        slab.Scale = new Vector3(1, 1, 0.3f);
        var body = new StaticBody3D { Position = Stone };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.3f, 3.5f, 0.6f) }, Position = Vector3.Up * 1.75f });
        AddChild(body);
        _painting = RockArt.Paint(this, _chest.Painting, Stone + new Vector3(0, 2.35f, 0.5f), 0, 1.9f, RockArt.Glowing);

        _plant = Kit.Place(this, Plant, new Vector3(0.5f, 0.15f, 0.2f), 0.4f, PlantSize);
        _beacon = new OmniLight3D { LightColor = new Color(0.6f, 1f, 0.5f), LightEnergy = 3f, OmniRange = 6f, Position = Vector3.Up * 1.2f };
        AddChild(_beacon);
        _warmth = new OmniLight3D { LightColor = new Color("FFC27A"), LightEnergy = 1.8f, OmniRange = 5.5f, Position = new Vector3(-0.6f, 2f, 1.4f) };
        AddChild(_warmth);
        _plant.Visible = _painting.Visible = _warmth.Visible = _planted;
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Planted"));
    }

    private void Grow()
    {
        _plant.Visible = _painting.Visible = _warmth.Visible = true;
        _plant.Scale = Vector3.One * 0.05f;
        _painting.Scale = Vector3.One * 0.05f;
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(_plant, "scale", Vector3.One * PlantSize, GrowSeconds).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_painting, "scale", Vector3.One, GrowSeconds / 3).SetTrans(Tween.TransitionType.Sine);
    }

    public override void _Process(double delta) => _beacon.Visible = Waiting;

    public override void _PhysicsProcess(double delta)
    {
        if (Simulate && Waiting && GetOverlappingBodies().Any(b => b is FairyCharacter)) Planted = true;
    }
}
