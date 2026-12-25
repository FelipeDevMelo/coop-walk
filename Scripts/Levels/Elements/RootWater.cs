using Godot;
using System.Collections.Generic;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// The water held back under the Mother Tree. Nothing to walk through: "open" means it runs, for good. It
/// fills its bed, and the old painting over it (<see cref="Mural"/>) comes alight. Origin where it springs, at
/// floor level; it runs along local +Z.
/// </summary>
public partial class RootWater : Door
{
    /// <summary>The paintings that light up.</summary>
    public List<MeshInstance3D> Mural { get; } = new();
    /// <summary>The outline of the water, half its width at each step along its length.</summary>
    public float[] Banks { get; set; } = System.Array.Empty<float>();

    private MeshInstance3D _water;
    private CpuParticles3D _spray;
    private OmniLight3D _light;
    private Tween _rising;

    protected override void Build()
    {
        float step = Size.Z / (Banks.Length - 1);
        var mesh = Organic.Sheet(Banks.Length - 1, 6, (j, k) => new Vector3(Banks[j] * (k / 3f - 1) + 0.25f * Mathf.Sin(j * 1.1f), 0, j * step), (_, _) => 1);
        _water = Organic.Add(this, mesh, new StandardMaterial3D
        {
            AlbedoColor = new Color(0.3f, 0.78f, 0.86f, 0.88f), EmissionEnabled = true, Emission = new Color("2FA7C4"), EmissionEnergyMultiplier = 0.9f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.05f,
        });
        _water.Visible = false;
        _light = new OmniLight3D { LightColor = new Color("8FF0FF"), LightEnergy = 0, OmniRange = 17, Position = new Vector3(0, 3, 3) };
        AddChild(_light);
        _spray = new CpuParticles3D
        {
            Emitting = false, Amount = 70, Lifetime = 1.1f, Direction = new Vector3(0, 1, 0.6f), Spread = 22, InitialVelocityMin = 2.5f, InitialVelocityMax = 4.5f, Gravity = Vector3.Down * 9,
            Mesh = new SphereMesh
            {
                Radius = 0.07f, Height = 0.14f, RadialSegments = 5, Rings = 3,
                Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.75f, 1.2f, 1.3f) },
            },
        };
        AddChild(_spray);
    }

    protected override void Animate()
    {
        _rising?.Kill();
        _water.Visible = _spray.Emitting = Open;
        if (!Open) return;
        _water.Scale = new Vector3(0.1f, 1, 0.02f);
        _rising = CreateTween().SetParallel();
        _rising.TweenProperty(_water, "scale", Vector3.One, 3.5).SetTrans(Tween.TransitionType.Sine);
        _rising.TweenProperty(_light, "light_energy", 9f, 3);
        foreach (var painting in Mural)
            if (painting.MaterialOverride is StandardMaterial3D paint)
            {
                paint.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                _rising.TweenProperty(paint, "albedo_color", RockArt.Glowing, 2.5);
            }
    }

    public override void _ExitTree() => _rising?.Kill();
}
