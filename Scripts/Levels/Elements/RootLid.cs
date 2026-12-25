using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// The piece of ground over the way down under the Mother Tree. Closed, it is floor like the rest; opening,
/// the earth falls in and the roots around it draw back. Origin at the bottom center, its top at floor level.
/// </summary>
public partial class RootLid : Door
{
    /// <summary>What is seen of the ground while it is closed (its triangles, taken out of the hub's).</summary>
    public MeshInstance3D Earth { get; set; }

    private CollisionShape3D _floor;
    private Node3D _roots;
    private Node3D _glow;
    private Tween _opening;

    protected override void Build()
    {
        _floor = new CollisionShape3D { Shape = new BoxShape3D { Size = Size }, Position = new Vector3(0, Size.Y / 2, 0) };
        AddChild(_floor);
        _roots = new Node3D { Position = Vector3.Up * Size.Y, Visible = false };
        AddChild(_roots);
        // The sap's light comes up through the hole
        _glow = new Node3D { Visible = false };
        AddChild(_glow);
        _glow.AddChild(new OmniLight3D { Position = Vector3.Up * 0.6f, LightColor = new Color("A8FF9A"), LightEnergy = 7f, OmniRange = 7.5f });
        _glow.AddChild(new MeshInstance3D
        {
            Position = Vector3.Up * 0.1f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new CylinderMesh { TopRadius = 1.9f, BottomRadius = 1.5f, Height = 3.4f, RadialSegments = 20, CapTop = false, CapBottom = false },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                AlbedoColor = new Color(0.6f, 1.3f, 0.55f, 0.35f),
                TextureRepeat = false,
                // Thinner and thinner toward the top (the side of a cylinder is the upper half of its texture)
                AlbedoTexture = new GradientTexture2D
                {
                    FillFrom = Vector2.Zero, FillTo = Vector2.Down * 0.5f,
                    Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { new Color(1, 1, 1, 0), Colors.White } },
                },
            },
        });
        Atmosphere.Motes(_glow, Vector3.Up, new Vector3(1.4f, 1.6f, 1.6f), 24, "A8FF9A", 0.035f, 3f);
        var bark = Organic.Bark();
        // Around the hole, curling up and away from it; none across the way in, on its north side
        for (int i = 0; i < 17; i++)
        {
            float a = Mathf.Lerp(-0.95f, Mathf.Pi + 0.95f, i / 16f);
            var way = new Vector3(Mathf.Cos(a) * Size.X / 2, 0, Mathf.Sin(a) * Size.Z / 2) * 1.12f;
            var out_ = way.Normalized();
            float up = 0.45f + 0.5f * Mathf.Abs(Mathf.Sin(i * 2.3f));
            Organic.Add(_roots, Organic.Limb(new[] { way * 0.93f + Vector3.Down * 0.9f, way + Vector3.Down * 0.1f, way + out_ * 0.35f + Vector3.Up * up, way + out_ * 1f + Vector3.Up * up * 0.8f, way + out_ * 1.5f + Vector3.Up * (up - 0.75f) }, 0.34f, 0.1f, i, 7), bark);
        }
    }

    protected override void Animate()
    {
        _floor.SetDeferred(CollisionShape3D.PropertyName.Disabled, Open);
        _roots.Visible = _glow.Visible = Open;
        _roots.Scale = Open ? new Vector3(0.8f, 0.1f, 0.8f) : Vector3.One;
        _opening?.Kill();
        _opening = CreateTween().SetParallel();
        _opening.TweenProperty(_roots, "scale", Vector3.One, 1.4).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        if (Earth == null) return;
        Earth.Visible = true;
        _opening.TweenProperty(Earth, "position:y", Earth.Position.Y - (Open ? 4f : 0f), 0.7).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        _opening.Chain().TweenCallback(Callable.From(() => Earth.Visible = !Open));
    }

    public override void _ExitTree() => _opening?.Kill();
}
