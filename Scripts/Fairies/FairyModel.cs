using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// A fairy's look and motion. The model comes from Blender (tools/art/make_fairies.py) as separate
/// pieces with their origin at the joint, which are moved here: legs and arms swing while walking,
/// tuck and spread in the air, wings flap. Faces -Z, origin at the feet, about 1.8 tall (the parent
/// scales it per fairy).
/// </summary>
public partial class FairyModel : Node3D
{
    public FairyType Fairy { get; set; }

    private Node3D _model;
    private Node3D _wingL, _wingR, _armL, _armR, _legL, _legR;
    private float _flapTime;
    private float _walkTime;
    private float _walk;  // 0 standing .. 1 running, eased
    private float _air;   // 0 on the ground .. 1 airborne, eased

    private ToonFairyModel _toon; // the fairies already redone in the cel-shaded style

    public override void _Ready()
    {
        _toon = Fairy switch
        {
            FairyType.Heavy => new JaruModel(),
            FairyType.Small => new SumareModel(),
            FairyType.Swift => new IpeModel(),
            _ => null,
        };
        if (_toon != null)
        {
            AddChild(_toon);
            return;
        }
        _model = GD.Load<PackedScene>($"res://Assets/Models/fairy_{Fairy.ToString().ToLowerInvariant()}.glb")
            .Instantiate<Node3D>();
        AddChild(_model);
        Node3D Piece(string name) => _model.FindChild(name, true, false) as Node3D;
        (_wingL, _wingR) = (Piece("WingL"), Piece("WingR"));
        (_armL, _armR) = (Piece("ArmL"), Piece("ArmR"));
        (_legL, _legR) = (Piece("LegL"), Piece("LegR"));
        foreach (var wing in new[] { _wingL, _wingR })
            if (wing is MeshInstance3D mesh) mesh.MaterialOverride = WingMaterial();
    }

    private StandardMaterial3D WingMaterial()
    {
        var color = Fairy switch
        {
            FairyType.Heavy => new Color("BFF2C0"),
            FairyType.Small => new Color("E6BCFF"),
            FairyType.Swift => new Color("FFF0A0"),
            _ => new Color("C8FFF0"),
        };
        return new StandardMaterial3D
        {
            AlbedoColor = new Color(color, 0.42f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 0.35f,
        };
    }

    /// <summary>Called every frame with what the fairy is doing, as observed from her motion.</summary>
    public void Animate(float delta, bool airborne, float horizontalSpeed)
    {
        _toon?.Animate(delta, airborne, horizontalSpeed);
        if (_model == null) return;
        _air = Mathf.MoveToward(_air, airborne ? 1f : 0f, delta * 6f);
        _walk = Mathf.MoveToward(_walk, airborne ? 0f : Mathf.Clamp(horizontalSpeed / 5f, 0f, 1f), delta * 5f);
        _walkTime += delta * (4f + horizontalSpeed * 1.4f);
        _flapTime += delta * Mathf.Lerp(5f, 24f, _air);

        float flap = Mathf.Sin(_flapTime) * Mathf.Lerp(0.28f, 0.85f, _air);
        _wingL.Rotation = new Vector3(0, -0.35f + flap, 0);
        _wingR.Rotation = new Vector3(0, 0.35f - flap, 0);

        // Walking: legs and arms swing opposite to each other. In the air: legs trail, arms open.
        float swing = Mathf.Sin(_walkTime) * 0.8f * _walk;
        float breathe = Mathf.Sin(_flapTime * 0.35f);
        _legL.Rotation = new Vector3(Mathf.Lerp(swing, -0.35f, _air), 0, 0);
        _legR.Rotation = new Vector3(Mathf.Lerp(-swing, -0.6f, _air), 0, 0);
        float spread = Mathf.Lerp(0.06f * breathe, 0.85f, _air);
        _armL.Rotation = new Vector3(-swing * 0.7f, 0, -spread);
        _armR.Rotation = new Vector3(swing * 0.7f, 0, spread);

        // Bob with each step, float gently when flying, lean into the run
        float bob = Mathf.Abs(Mathf.Sin(_walkTime)) * 0.06f * _walk + Mathf.Sin(_flapTime * 0.25f) * 0.04f * _air;
        _model.Position = new Vector3(0, bob, 0);
        _model.Rotation = new Vector3(-0.14f * _walk - 0.1f * _air, 0, 0);
    }
}
