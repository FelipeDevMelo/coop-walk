using Godot;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The giant candelabra mandacaru at the end of the level: a trunk with thorn steps spiralling up to
/// a crown where the sprout waits, and arms rising around it. Its flower opens when the area blooms.
/// </summary>
public partial class Colossus : Node3D
{
    public const float CrownHeight = 31.5f;
    private const float TrunkRadius = 8.5f;
    private const float StepRise = 0.75f;

    private readonly StandardMaterial3D _skin = new() { AlbedoColor = new Color("2A2620"), Roughness = 0.95f };
    private readonly StandardMaterial3D _thorn = new() { AlbedoColor = new Color("8D7350"), Roughness = 0.95f };
    private Node3D _flower;

    public override void _Ready()
    {
        Piece(new Vector3(0, -4, 0), new Vector3(0, CrownHeight, 0), TrunkRadius + 0.8f, TrunkRadius, cap: false); // flat on top: the crown is a floor
        Solid(new Transform3D(Basis.Identity, new Vector3(0, CrownHeight / 2 - 2, 0)),
            new CylinderShape3D { Radius = TrunkRadius, Height = CrownHeight + 4 });

        // angle, reach, top height; the south side stays open so the sprout is seen from the trail
        (float Angle, float Reach, float Top)[] arms =
        {
            (-0.15f, 21, 88), (0.45f, 16, 72), (3.25f, 22, 84), (2.65f, 15, 67),
            (3.9f, 19, 98), (5.45f, 19, 93), (4.7f, 9, 116),
        };
        foreach (var arm in arms)
        {
            var outward = new Vector3(Mathf.Cos(arm.Angle), 0, Mathf.Sin(arm.Angle));
            var a = outward * (TrunkRadius - 2) + Vector3.Up * (CrownHeight - 2);
            var d = outward * arm.Reach + Vector3.Up * arm.Top;
            var b = a + outward * (arm.Reach - TrunkRadius + 4);
            var c = outward * arm.Reach + Vector3.Up * (CrownHeight + 18);
            const int parts = 14;
            var from = a;
            for (int i = 1; i <= parts; i++)
            {
                var to = a.BezierInterpolate(b, c, d, i / (float)parts);
                Piece(from, to, Mathf.Lerp(4f, 2.7f, (i - 1f) / parts), Mathf.Lerp(4f, 2.7f, i / (float)parts));
                from = to;
            }
        }

        // Thorn steps: each one a jump any fairy can make, the last one level with the crown
        int steps = Mathf.RoundToInt(CrownHeight / StepRise);
        float step = 1.75f / (TrunkRadius + 2.3f);
        for (int i = 0; i < steps; i++)
        {
            float angle = Mathf.Pi / 2 - (steps - 1 - i) * step;
            var basis = new Basis(Vector3.Up, -angle);
            var at = basis * new Vector3(TrunkRadius + 2.3f, (i + 1) * StepRise - 0.3f, 0);
            var size = new Vector3(5.4f, 0.6f, 2.5f);
            var place = new Transform3D(basis, at);
            AddChild(new MeshInstance3D { Transform = place, Mesh = new PrismMesh { Size = size }, MaterialOverride = _thorn });
            AddChild(new MeshInstance3D { Transform = place, Mesh = new BoxMesh { Size = size }, MaterialOverride = _thorn });
            Solid(place, new BoxShape3D { Size = size });
        }

        BuildFlower();
    }

    public void Bloom(double seconds)
    {
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(_skin, "albedo_color", new Color("5D8A35"), seconds);
        _flower.Visible = true;
        tween.TweenProperty(_flower, "scale", Vector3.One, seconds + 1.5)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    private void BuildFlower()
    {
        var top = new Vector3(Mathf.Cos(4.7f) * 9, 118, Mathf.Sin(4.7f) * 9);
        _flower = new Node3D { Position = top, Scale = Vector3.One * 0.01f, Visible = false };
        AddChild(_flower);
        var petal = new StandardMaterial3D
        {
            AlbedoColor = new Color("FFF8EA"), EmissionEnabled = true,
            Emission = new Color("FFF0C8"), EmissionEnergyMultiplier = 0.35f,
        };
        for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < 10; i++)
            {
                var basis = new Basis(Vector3.Up, Mathf.Tau * i / 10 + ring * 0.3f) * new Basis(Vector3.Right, 1.05f - ring * 0.5f);
                _flower.AddChild(new MeshInstance3D
                {
                    Transform = new Transform3D(basis * Basis.FromScale(new Vector3(3.4f, 13 - ring * 3, 1.3f)), basis.Y * (6 - ring)),
                    Mesh = new SphereMesh { RadialSegments = 7, Rings = 4 },
                    MaterialOverride = petal,
                });
            }
    }

    private void Piece(Vector3 from, Vector3 to, float bottom, float top, bool cap = true)
    {
        var up = (to - from).Normalized();
        var side = up.Cross(Mathf.Abs(up.Z) > 0.99f ? Vector3.Right : Vector3.Back).Normalized();
        AddChild(new MeshInstance3D
        {
            Transform = new Transform3D(new Basis(side, up, side.Cross(up)), (from + to) / 2),
            Mesh = new CylinderMesh { BottomRadius = bottom, TopRadius = top, Height = from.DistanceTo(to), RadialSegments = 8, Rings = 0 },
            MaterialOverride = _skin,
        });
        if (!cap) return;
        AddChild(new MeshInstance3D
        {
            Position = to,
            Mesh = new SphereMesh { Radius = top, Height = top * 2, RadialSegments = 8, Rings = 4 },
            MaterialOverride = _skin,
        });
    }

    private void Solid(Transform3D place, Shape3D shape)
    {
        var body = new StaticBody3D { Transform = place, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = shape });
        AddChild(body);
    }
}
