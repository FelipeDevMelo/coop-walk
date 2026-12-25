using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A gourd full of water hung on a cord, that only something thrown breaks (a <see cref="Jar"/> in every
/// other way). The water falls on what grows below. Origin under the gourd.
/// </summary>
public partial class HangingGourd : Jar
{
    /// <summary>From the top of the gourd up to the branch.</summary>
    [Export] public float Cord { get; set; } = 1f;

    private CpuParticles3D _water;

    protected override Node3D BuildLook()
    {
        var look = new Node3D();
        AddChild(look);
        var shell = new StandardMaterial3D { AlbedoColor = new Color("C08A3A"), Roughness = 0.8f };
        look.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.42f * Size, Height = 0.76f * Size }, MaterialOverride = shell, Position = Vector3.Up * 0.38f * Size });
        look.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.22f * Size, Height = 0.5f * Size }, MaterialOverride = shell, Position = Vector3.Up * 0.85f * Size });
        Organic.Add(look, Organic.Limb(new[] { Vector3.Up * Size, new Vector3(0.08f, Size + Cord / 2, 0), Vector3.Up * (Size + Cord) }, 0.05f, 0.05f), Organic.Bark());
        foreach (float side in new[] { 0f, Mathf.Pi })
            RockArt.Paint(look, "water", new Vector3(0, 0.38f * Size, side == 0 ? 0.45f * Size : -0.45f * Size), side, 0.55f * Size, RockArt.Chalk);

        _water = new CpuParticles3D
        {
            Emitting = false, OneShot = true, Amount = 140, Lifetime = 1.5f, Explosiveness = 0.5f, Direction = Vector3.Down, Spread = 25,
            InitialVelocityMin = 1f, InitialVelocityMax = 4f, Gravity = Vector3.Down * 14, Position = Vector3.Up * 0.4f * Size,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.4f * Size,
            Mesh = new SphereMesh
            {
                Radius = 0.1f, Height = 0.2f, RadialSegments = 4, Rings = 2,
                Material = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.55f, 0.75f, 0.95f, 0.8f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    EmissionEnabled = true, Emission = new Color("4F7FA8"),
                },
            },
        };
        AddChild(_water);
        return look;
    }

    protected override void OnBroken() => _water?.Restart();
}
