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
    private const float TrunkRadius = 8.5f;
    private const float StepRise = 0.75f;
    private const float StepRadius = TrunkRadius + 2.3f;
    private const float StepSpacing = 1.75f / StepRadius; // radians between steps

    /// <summary>The thorn steps up the trunk; the last one is level with the crown.</summary>
    public static readonly int StepCount = Mathf.RoundToInt(CrownHeight / StepRise);

    /// <summary>Step i's middle (its top face), from the colossus' origin.</summary>
    public static Vector3 StepTop(int i)
    {
        float angle = StepAngle(i);
        return new Vector3(Mathf.Cos(angle) * StepRadius, (i + 1) * StepRise, Mathf.Sin(angle) * StepRadius);
    }

    private static float StepAngle(float i) => Mathf.Pi / 2 - (StepCount - 1 - i) * StepSpacing;

    private readonly StandardMaterial3D _skin = new() { AlbedoColor = new Color("2A2620"), Roughness = 0.95f, VertexColorUseAsAlbedo = true };
    private readonly StandardMaterial3D _thorn = Organic.Paint("7D6347", "A5845A");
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

        BuildClimb();
        BuildFlower();
    }

    /// <summary>
    /// The way up: thorns grown out of the trunk, held by great vines coiled round it. Each step is a jump any
    /// fairy can make, the last one level with the crown; what is walked on is a plain box under the look.
    /// </summary>
    private void BuildClimb()
    {
        var random = new RandomNumberGenerator { Seed = 42 };
        float R(float most) => random.RandfRange(-most, most);
        for (int i = 0; i < StepCount; i++)
        {
            var size = new Vector3(5.4f, 0.6f, 2.5f);
            Solid(new Transform3D(new Basis(Vector3.Up, -StepAngle(i)), StepTop(i) + Vector3.Down * 0.3f), new BoxShape3D { Size = size });

            // From inside the trunk outward (local X), flat where it is walked on, the tip curling up past the edge
            float thick = random.RandfRange(0.46f, 0.58f), skew = R(0.3f), reach = random.RandfRange(3.3f, 4.2f), curl = random.RandfRange(0.1f, 1.3f);
            var points = new Vector3[]
            {
                new(-3.4f, -thick - 0.35f, 0), new(-1.8f, -thick, skew * 0.3f), new(0, -thick + 0.02f, -skew * 0.3f),
                new(1.7f, -thick * 0.85f, skew * 0.5f), new(2.8f, -thick * 0.7f, skew), new(reach, curl - 0.35f, skew * 1.8f),
            };
            var thorn = Organic.Add(this, Organic.Limb(points, thick * 1.1f, 0.04f, i * 1.7f, 10, taper: 5), _thorn, StepTop(i), -StepAngle(i) + R(0.05f));
            thorn.Scale = new Vector3(1, 1, 1.9f);
        }

        // The vines the thorns grow from: along the trunk, under the middle and along the outer edge
        (float Away, float Down, float Thick)[] vines = { (-2.1f, 0.75f, 0.75f), (-0.3f, 1.35f, 0.6f), (1.5f, 1.05f, 0.5f), (2.4f, 0.7f, 0.42f) };
        for (int v = 0; v < vines.Length; v++)
        {
            var (away, down, thick) = vines[v];
            var points = new System.Collections.Generic.List<Vector3>();
            for (float i = -4; i < StepCount; i += 2)
                points.Add(Along(i, away + 0.35f * Mathf.Sin(i * 0.45f + v * 2) + R(0.12f), down + 0.2f * Mathf.Sin(i * 0.6f + v)));
            points.Add(Along(StepCount + 1.5f, -3.5f, 2f)); // the end goes back into the trunk
            Organic.Add(this, Organic.Limb(points.ToArray(), thick, thick * 0.6f, v * 2.3f, 9), _thorn);
        }
    }

    /// <summary>A point beside or under the climb, at a step or between two.</summary>
    private static Vector3 Along(float step, float away, float down) =>
        new(Mathf.Cos(StepAngle(step)) * (StepRadius + away), (step + 1) * StepRise - down, Mathf.Sin(StepAngle(step)) * (StepRadius + away));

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
    private static ArrayMesh Ribbed(float bottom, float top, float height)
    {
        const int around = Ribs * 6;
        int rings = Mathf.Max(2, Mathf.CeilToInt(height / 2f));
        var tool = new SurfaceTool();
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
