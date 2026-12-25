using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The giant candelabra mandacaru at the end of the level: a trunk with thorns and vines spiralling up to
/// a crown where the sprout waits, and arms rising around it. Its flower opens when the area blooms.
/// </summary>
public partial class Colossus : Node3D
{
    public const float CrownHeight = 31.5f;
    private const float TrunkRadius = Climb.TrunkRadius;

    private readonly StandardMaterial3D _skin = new() { AlbedoColor = new Color("2A2620"), Roughness = 0.95f, VertexColorUseAsAlbedo = true };
    private readonly StandardMaterial3D _thorn = Climb.Material();
    private Node3D _flower;

    public override void _Ready()
    {
        Piece(new Vector3(0, -4, 0), new Vector3(0, CrownHeight, 0), TrunkRadius + 0.8f, TrunkRadius, cap: false); // flat on top: the crown is a floor
        const float lid = 0.6f;
        Organic.Add(this, Organic.Shell(lid, y => y > lid - 0.02f ? 0 : TrunkRadius + 0.1f, 0.15f, 3f), _skin, Vector3.Up * (CrownHeight - lid));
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

        BuildClimb();
        BuildFlower();
    }

    /// <summary>
    /// The way up: each step is a jump any fairy can make, a plain box under the look of a thorn. The
    /// stretches left out are puzzles' to bring back (<see cref="ThornSteps"/>).
    /// </summary>
    private void BuildClimb()
    {
        for (int i = 0; i < Climb.StepCount; i++)
        {
            if (i is >= Nest.FirstMissing and <= Nest.LastMissing) continue;
            var place = new Transform3D(Climb.StepBasis(i), Climb.StepTop(i));
            Solid(place.TranslatedLocal(Vector3.Down * Climb.StepSize.Y / 2), new BoxShape3D { Size = Climb.StepSize });
            var holder = new Node3D { Transform = place };
            AddChild(holder);
            Climb.Thorn(holder, i, _thorn);
        }
        Climb.Vines(this, -4, Nest.FirstMissing - 1, _thorn);
        Climb.Vines(this, Nest.LastMissing + 1, Climb.StepCount - 1, _thorn);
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
            Mesh = Ribbed(bottom, top, from.DistanceTo(to)),
            MaterialOverride = _skin,
        });
        if (!cap) return;
        AddChild(new MeshInstance3D
        {
            Position = to,
            Mesh = new SphereMesh { Radius = top * 0.93f, Height = top * 1.86f, RadialSegments = 20, Rings = 10 },
            MaterialOverride = _skin,
        });
    }

    private const int Ribs = 10;

    /// <summary>
    /// A cactus column like the small mandacaru's: ten rounded ribs, the crests painted lighter than the
    /// grooves (the material uses the vertex colors), centred on its middle like a CylinderMesh.
    /// </summary>
    public static ArrayMesh Ribbed(float bottom, float top, float height)
    {
        const int around = Ribs * 6;
        int rings = Mathf.Max(2, Mathf.CeilToInt(height / 2f));
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetSmoothGroup(0);
        Vector3 At(int j, int k)
        {
            float t = j / (float)rings, a = Mathf.Tau * k / around;
            float r = Mathf.Lerp(bottom, top, t) * (1 - 0.12f * (0.5f - 0.5f * Mathf.Cos(a * Ribs)));
            return new Vector3(Mathf.Cos(a) * r, (t - 0.5f) * height, Mathf.Sin(a) * r);
        }
        Color Shade(int k)
        {
            float crest = 0.5f + 0.5f * Mathf.Cos(Mathf.Tau * k / around * Ribs);
            float v = 0.72f + 0.38f * crest;
            return new Color(v, v, v);
        }
        for (int j = 0; j < rings; j++)
            for (int k = 0; k < around; k++)
            {
                int k1 = (k + 1) % around;
                void V(int jj, int kk) { tool.SetColor(Shade(kk)); tool.AddVertex(At(jj, kk)); }
                V(j, k); V(j + 1, k1); V(j + 1, k); // clockwise seen from outside
                V(j, k); V(j, k1); V(j + 1, k1);
            }
        tool.Index();
        tool.GenerateNormals();
        return tool.Commit();
    }

    private void Solid(Transform3D place, Shape3D shape)
    {
        var body = new StaticBody3D { Transform = place, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = shape });
        AddChild(body);
    }
}
