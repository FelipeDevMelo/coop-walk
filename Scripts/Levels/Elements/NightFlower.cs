using Godot;
using System.Collections.Generic;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// The flower of a mandacaru: a bud that swells once its root is watered, and opens for a moth. Its
/// <see cref="LightMoth"/> comes to it only while Irupe shines close by, and pollinates it for good.
/// The host decides and replicates <see cref="Pollinated"/>; the rest follows from it. Origin at the flower's base.
/// </summary>
public partial class NightFlower : Node3D, ITrigger, IKept
{
    /// <summary>How near her light must be: from the ground it is not.</summary>
    public const float LightReach = 3.7f;
    private const double SipSeconds = 1;

    /// <summary>What waters the root.</summary>
    [Export] public NodePath Water { get; set; } = "";

    private readonly List<Node3D> _petals = new();
    private ITrigger _water;
    private bool _pollinated;
    private double _sipped;
    private float _bud, _open;
    private OmniLight3D _glow;

    [Export]
    public bool Pollinated
    {
        get => _pollinated;
        set
        {
            if (_pollinated || !value) return;
            _pollinated = true;
            GD.Print($"{Name} pollinated");
        }
    }

    public bool IsActive => _pollinated;
    public bool Watered => _water is { IsActive: true };
    /// <summary>In bloom and still waiting for its moth.</summary>
    public bool Calls => Watered && !_pollinated;

    public int Kept { get => Pollinated ? 1 : 0; set => Pollinated = value != 0; }

    public override void _Ready()
    {
        _water = GetNodeOrNull(Water) as ITrigger;
        if (_water == null) GD.PushWarning($"{Name}: water '{Water}' not found or not a trigger");
        var white = new StandardMaterial3D { AlbedoColor = new Color("FFF6E8"), EmissionEnabled = true, Emission = new Color("FFE2C0"), EmissionEnergyMultiplier = 0.35f };
        var green = new StandardMaterial3D { AlbedoColor = new Color("8FBF52") };
        for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < 9; i++)
            {
                var petal = new Node3D { Rotation = new Vector3(0, (i + ring * 0.5f) * Mathf.Tau / 9, 0) };
                AddChild(petal);
                petal.AddChild(new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 5 }, MaterialOverride = ring == 0 ? green : white,
                    Scale = new Vector3(0.36f, 1.15f - 0.1f * ring, 0.1f), Position = new Vector3(0, 0.55f, 0),
                });
                _petals.Add(petal);
            }
        AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f }, Position = Vector3.Up * 0.25f,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("FFD23C"), EmissionEnabled = true, Emission = new Color("FFC020"), EmissionEnergyMultiplier = 0.6f },
        });
        _glow = new OmniLight3D { LightColor = new Color("FFF0D8"), LightEnergy = 0, OmniRange = 6f, Position = Vector3.Up };
        AddChild(_glow);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Pollinated"));
        Pose();
    }

    /// <summary>Host: the moth is on it for this long; true once it is done.</summary>
    public void Sip(float dt)
    {
        _sipped += dt;
        if (_sipped >= SipSeconds) Pollinated = true;
    }

    public override void _Process(double delta)
    {
        // It opens when watered, and withers away as the fruit forms
        float bud = Calls ? 1 : 0, open = Calls ? 1 : 0;
        if (Mathf.IsEqualApprox(_bud, bud) && Mathf.IsEqualApprox(_open, open)) return;
        _bud = Mathf.MoveToward(_bud, bud, (float)delta * 0.8f);
        _open = Mathf.MoveToward(_open, _bud > 0.95f ? open : 0, (float)delta * 0.7f);
        Pose();
    }

    private void Pose()
    {
        Visible = _bud > 0.01f;
        Scale = Vector3.One * Mathf.Max(0.01f, _bud * 1.25f);
        for (int i = 0; i < _petals.Count; i++)
            _petals[i].Rotation = _petals[i].Rotation with { X = Mathf.Lerp(0.12f, i < 9 ? 1.25f : 0.85f, _open) };
        _glow.LightEnergy = 1.6f * _open;
    }
}
