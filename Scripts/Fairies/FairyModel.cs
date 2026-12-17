using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// A fairy's look and motion: picks her cel-shaded model (each built by its own Blender script in
/// tools/art/ and posed in code) and passes on what she is doing every frame. Faces -Z, origin at the
/// feet, about 1.8 tall (the parent scales it per fairy).
/// </summary>
public partial class FairyModel : Node3D
{
    public FairyType Fairy { get; set; }

    private ToonFairyModel _toon;

    public override void _Ready()
    {
        _toon = Fairy switch
        {
            FairyType.Heavy => new JaruModel(),
            FairyType.Small => new SumareModel(),
            FairyType.Swift => new IpeModel(),
            _ => new IrupeModel(),
        };
        AddChild(_toon);
    }

    /// <summary>Called every frame with what the fairy is doing, as observed from her motion.</summary>
    public void Animate(float delta, bool airborne, float horizontalSpeed) =>
        _toon?.Animate(delta, airborne, horizontalSpeed);
}
