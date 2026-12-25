using Godot;
using System;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// The fruit that makes Jaru's spines grow, so she can cling to spiny walls. It forms when its
/// <see cref="Flower"/> is pollinated, falls among thorns where only Sumare gets, and rides on her head until
/// she meets Jaru, who eats it. The power belongs to the group for good.
/// The host decides and replicates <see cref="Stage"/>. Origin where it lies among the thorns.
/// </summary>
public partial class SpineFruit : Node3D, IHostSimulated, ITrigger, IKept
{
    public enum Stages { Unripe, Fallen, WithSmall, Eaten }

    private const float PickReach = 1.1f, GiveReach = 0.9f;
    private const double FallSeconds = 2.2;

    /// <summary>Raised on every peer at each new stage.</summary>
    public event Action<Stages> Advanced;

    public bool Simulate { get; set; }
    public FairyRoster Roster { get; set; }

    [Export] public NodePath Flower { get; set; } = "";

    private ITrigger _flower;
    private Stages _stage;
    private Node3D _look;
    private double _since;

    [Export]
    public Stages Stage
    {
        get => _stage;
        set
        {
            if (value <= _stage) return; // it never goes back
            _stage = value;
            _since = 0;
            GD.Print($"{Name}: {value}");
            Advanced?.Invoke(value);
        }
    }

    public bool Eaten => _stage == Stages.Eaten;
    public bool IsActive => Eaten;

    public int Kept { get => (int)_stage; set => Stage = (Stages)Mathf.Clamp(value, 0, (int)Stages.Eaten); }

    public override void _Ready()
    {
        _flower = GetNodeOrNull(Flower) as ITrigger;
        if (_flower == null) GD.PushWarning($"{Name}: flower '{Flower}' not found or not a trigger");
        _look = new Node3D { Visible = false };
        AddChild(_look);
        // Like a mandacaru's: a magenta egg, split to show white flesh with black seeds
        _look.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.36f, Height = 0.95f, RadialSegments = 14, Rings = 8 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("D8285F"), EmissionEnabled = true, Emission = new Color("B01848"), EmissionEnergyMultiplier = 0.5f },
        });
        _look.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.22f, Height = 0.7f, RadialSegments = 12, Rings = 6 }, Position = new Vector3(0, 0.02f, 0.19f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("FFF6EE"), EmissionEnabled = true, Emission = new Color("FFE8DC"), EmissionEnergyMultiplier = 0.3f },
        });
        var seed = new StandardMaterial3D { AlbedoColor = new Color("2A1A1E") };
        for (int i = 0; i < 9; i++)
            _look.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.028f, Height = 0.056f, RadialSegments = 6, Rings = 3 }, MaterialOverride = seed,
                Position = new Vector3(0.1f * Mathf.Sin(i * 2.4f), -0.2f + 0.05f * i, 0.4f - 0.9f * Mathf.Pow(-0.2f + 0.05f * i, 2)),
            });
        _look.AddChild(new OmniLight3D { LightColor = new Color("FF7FA8"), LightEnergy = 1.6f, OmniRange = 4.5f, Position = Vector3.Up * 0.5f });
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Stage"));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Simulate || Roster == null) return;
        var small = Roster[FairyType.Small];
        var heavy = Roster[FairyType.Heavy];
        if (_stage == Stages.Unripe && _flower is { IsActive: true }) Stage = Stages.Fallen;
        else if (_stage == Stages.Fallen && _since > FallSeconds && small.GlobalPosition.DistanceTo(GlobalPosition) < PickReach) Stage = Stages.WithSmall;
        else if (_stage == Stages.WithSmall && small.GlobalPosition.DistanceTo(heavy.GlobalPosition) < small.Radius + heavy.Radius + GiveReach) Stage = Stages.Eaten;
    }

    public override void _Process(double delta)
    {
        _since += delta;
        _look.Visible = _stage is Stages.Fallen or Stages.WithSmall || Eaten && _since < 1;
        if (!_look.Visible) return;
        _look.RotateY((float)delta * 0.8f);
        if (_stage == Stages.Fallen && _flower is Node3D from)
        {
            // It swells where the flower was, then drops
            float t = (float)(_since / FallSeconds), fall = Mathf.Clamp((t - 0.6f) / 0.4f, 0, 1);
            _look.Scale = Vector3.One * Mathf.Clamp(t / 0.5f, 0.05f, 1);
            _look.GlobalPosition = (from.GlobalPosition + Vector3.Up * 0.3f).Lerp(GlobalPosition, fall) with
            {
                Y = Mathf.Lerp(from.GlobalPosition.Y + 0.3f, GlobalPosition.Y, fall * fall),
            };
        }
        else if (Roster != null)
        {
            var who = Roster[Eaten ? FairyType.Heavy : FairyType.Small];
            var over = who.GlobalPosition + Vector3.Up * (who.BodyHeight + (Eaten ? 0.1f : 0.65f));
            _look.GlobalPosition = _look.GlobalPosition.Lerp(over, 1 - Mathf.Exp(-14 * (float)delta));
            _look.Scale = Vector3.One * (Eaten ? Mathf.Max(0.02f, 1 - (float)_since) : 0.8f);
        }
    }
}
