using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A root along the ground from a <see cref="SeedBed"/> to where the ground opens. It lights up when the seed
/// is planted, so four of them say how many are missing and where to look; once the water under the tree
/// is free (<see cref="Water"/>) it runs in them. Every peer reads it from those, so nothing here is synced.
/// </summary>
public partial class RootVein : Node3D
{
    private static readonly Color Asleep = new("5A4638"), Sap = new("8CFF8A"), Blue = new("58D8F0");

    [Export] public NodePath Bed { get; set; } = "";
    [Export] public NodePath Water { get; set; } = "";
    public Vector3[] Points { get; set; }

    private SeedBed _bed;
    private Door _water;
    private StandardMaterial3D _bark;
    private float _lit, _wet;

    public override void _Ready()
    {
        _bed = GetNode<SeedBed>(Bed);
        _water = GetNode<Door>(Water);
        _bark = new StandardMaterial3D { AlbedoColor = Asleep, Roughness = 1, EmissionEnabled = true, Emission = Colors.Black };
        Organic.Add(this, Organic.Limb(Points, 0.24f, 0.15f, Points[0].X, 7), _bark);
    }

    public override void _Process(double delta)
    {
        _lit = Mathf.MoveToward(_lit, _bed.Planted ? 1 : 0, (float)delta * 0.5f);
        _wet = Mathf.MoveToward(_wet, _water.Open ? 1 : 0, (float)delta * 0.4f);
        if (_lit == 0) return;
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 1.6f + Points[0].X);
        var glow = Sap.Lerp(Blue, _wet);
        _bark.AlbedoColor = Asleep.Lerp(glow, _lit * 0.7f);
        _bark.Emission = glow;
        _bark.EmissionEnergyMultiplier = _lit * pulse * 0.9f;
    }
}
