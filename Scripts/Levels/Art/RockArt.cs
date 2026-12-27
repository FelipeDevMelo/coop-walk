using Godot;
using System.Collections.Generic;

namespace CoopWalk.Levels.Art;

/// <summary>
/// Signs and figures like the rock paintings of the Caatinga, drawn in code from a few strokes with an
/// uneven brush: on cave walls, stones and clay jars. Each is one small shared texture.
/// </summary>
public static class RockArt
{
    public static readonly Color Ochre = new("A5371C"), Chalk = new("FFE9C9"), Glowing = new(1.5f, 0.6f, 0.25f);

    private const int Pixels = 128;
    private const float Brush = 0.085f;
    private static readonly Dictionary<string, ImageTexture> Made = new();

    /// <summary>A flat painting facing +Z before the yaw.</summary>
    public static MeshInstance3D Paint(Node parent, string name, Vector3 at, float yaw, float width, Color color)
    {
        var quad = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = Vector2.One * width },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = Texture(name),
                AlbedoColor = color,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = color == Glowing ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
                Roughness = 1f,
            },
            Position = at,
            Rotation = new Vector3(0, yaw, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(quad);
        return quad;
    }

    /// <summary>The strokes of a figure, from -1 to 1 with y up.</summary>
    private static Vector2[][] Strokes(string name) => name switch
    {
        "sun" => new[] { Ring(0, 0, 0.36f), Line(0, 0.58f, 0, 0.86f), Line(0, -0.58f, 0, -0.86f), Line(0.58f, 0, 0.86f, 0), Line(-0.58f, 0, -0.86f, 0),
            Line(0.42f, 0.42f, 0.62f, 0.62f), Line(-0.42f, 0.42f, -0.62f, 0.62f), Line(0.42f, -0.42f, 0.62f, -0.62f), Line(-0.42f, -0.42f, -0.62f, -0.62f) },
        "moon" => new[] { Arc(0, 0, 0.66f, 0.9f, 5.4f), Arc(0.36f, 0, 0.55f, 1.35f, 4.93f) },
        "water" => new[] { Wave(0.42f), Wave(0), Wave(-0.42f) },
        "spiral" => new[] { Spiral() },
        "hand" => new[] { Ring(0, -0.35f, 0.2f), Ring(0, -0.35f, 0.32f), Line(-0.3f, -0.1f, -0.42f, 0.42f), Line(-0.1f, 0, -0.13f, 0.66f), Line(0.1f, 0, 0.14f, 0.66f), Line(0.28f, -0.1f, 0.4f, 0.45f), Line(0.32f, -0.35f, 0.72f, -0.05f) },
        // Someone at the top of a way down, and the cave it ends in, with a light inside
        "descent" => new[] { Ring(-0.72f, 0.8f, 0.06f), Line(-0.72f, 0.68f, -0.72f, 0.36f), Line(-0.92f, 0.62f, -0.72f, 0.54f, -0.5f, 0.6f), Line(-0.86f, 0.12f, -0.72f, 0.36f, -0.58f, 0.12f),
            Line(-0.95f, 0.02f, -0.42f, 0.02f, -0.42f, -0.25f, -0.14f, -0.25f, -0.14f, -0.52f, 0.14f, -0.52f, 0.14f, -0.8f, 0.92f, -0.8f),
            Curve(16, t => new Vector2(0.56f - 0.34f * Mathf.Cos(t * Mathf.Pi), -0.8f + 0.72f * Mathf.Sin(t * Mathf.Pi))), Ring(0.56f, -0.5f, 0.06f), Line(0.56f, -0.36f, 0.56f, -0.27f), Line(0.42f, -0.5f, 0.35f, -0.5f), Line(0.7f, -0.5f, 0.77f, -0.5f) },
        "deer" => new[] { Line(-0.6f, 0.02f, 0.4f, 0.02f), Line(-0.6f, 0.12f, 0.4f, 0.12f), Line(-0.55f, 0, -0.65f, -0.62f), Line(-0.35f, 0, -0.32f, -0.62f), Line(0.2f, 0, 0.16f, -0.62f), Line(0.38f, 0, 0.48f, -0.62f),
            Line(0.38f, 0.1f, 0.62f, 0.45f, 0.84f, 0.38f), Line(0.6f, 0.45f, 0.5f, 0.9f), Line(0.55f, 0.68f, 0.3f, 0.8f), Line(0.64f, 0.45f, 0.8f, 0.88f), Line(-0.6f, 0.1f, -0.76f, 0.26f) },
        "people" => new[] { Ring(-0.45f, 0.6f, 0.08f), Line(-0.45f, 0.45f, -0.45f, -0.1f), Line(-0.8f, 0.4f, -0.45f, 0.25f, -0.05f, 0.45f), Line(-0.65f, -0.65f, -0.45f, -0.1f, -0.25f, -0.65f),
            Ring(0.42f, 0.5f, 0.08f), Line(0.42f, 0.35f, 0.42f, -0.18f), Line(-0.05f, 0.45f, 0.42f, 0.17f, 0.8f, 0.42f), Line(0.22f, -0.7f, 0.42f, -0.18f, 0.62f, -0.7f) },
        // A small one on the head of a spiny one, who holds on to a wall
        "climb" => new[] { Line(0.75f, -0.9f, 0.75f, 0.9f), Line(0.75f, -0.6f, 0.55f, -0.5f), Line(0.75f, 0, 0.55f, 0.1f), Line(0.75f, 0.5f, 0.55f, 0.6f), Line(-0.15f, -0.75f, -0.15f, 0.1f), Line(0.1f, -0.75f, 0.1f, 0.1f, -0.02f, 0.2f, -0.15f, 0.1f),
            Line(0.1f, -0.15f, 0.5f, 0), Line(0.1f, -0.4f, 0.5f, -0.3f), Line(-0.15f, -0.2f, -0.35f, -0.1f), Line(-0.15f, -0.5f, -0.35f, -0.4f), Ring(-0.02f, 0.8f, 0.07f), Line(-0.02f, 0.68f, -0.02f, 0.38f), Line(-0.4f, 0.75f, -0.02f, 0.55f, 0.3f, 0.75f) },
        "cactus" => new[] { Line(-0.12f, -0.85f, -0.12f, 0.55f), Line(0.12f, -0.85f, 0.12f, 0.55f), Line(-0.12f, -0.25f, -0.5f, -0.2f, -0.5f, 0.3f), Line(0.12f, -0.05f, 0.5f, 0, 0.5f, 0.45f), Line(-0.12f, 0.55f, -0.3f, 0.85f), Line(0, 0.55f, 0, 0.92f), Line(0.12f, 0.55f, 0.3f, 0.85f) },
        // The forests to come: an orchid, an ipe tree, a water lily, reeds over water
        "orchid" => new[] { Ring(0, 0.1f, 0.12f), Line(0, 0.24f, -0.16f, 0.6f, 0, 0.88f, 0.16f, 0.6f, 0, 0.24f), Line(-0.14f, 0.14f, -0.55f, 0.5f, -0.8f, 0.2f, -0.14f, 0.06f), Line(0.14f, 0.14f, 0.55f, 0.5f, 0.8f, 0.2f, 0.14f, 0.06f), Line(-0.1f, 0, -0.3f, -0.4f, 0, -0.55f, 0.3f, -0.4f, 0.1f, 0), Line(0, -0.55f, 0.1f, -0.9f) },
        "ipe" => new[] { Line(0, -0.88f, 0, 0.1f), Line(0, -0.2f, -0.35f, 0.15f), Line(0, -0.1f, 0.35f, 0.2f), Ring(-0.42f, 0.35f, 0.2f), Ring(0.42f, 0.38f, 0.2f), Ring(0, 0.62f, 0.24f), Line(-0.35f, -0.88f, 0.35f, -0.88f) },
        "lily" => new[] { Arc(0, -0.1f, 0.72f, 0.35f, 5.93f), Line(0.68f, 0.14f, 0, -0.1f, 0.68f, -0.35f), Line(-0.2f, 0.05f, -0.3f, 0.35f, 0, 0.2f, 0.12f, 0.42f, 0.16f, 0.05f) },
        "marsh" => new[] { Wave(-0.3f), Wave(-0.65f), Line(-0.45f, -0.1f, -0.5f, 0.6f), Line(0, -0.1f, 0.05f, 0.85f), Line(0.45f, -0.1f, 0.4f, 0.5f), Line(-0.5f, 0.5f, -0.5f, 0.75f), Line(0.4f, 0.4f, 0.38f, 0.68f) },
        // Water inside a ring of thorns
        "spring" => ThornRing(),
        // The clue: a jar with the sun on it
        "sunjar" => new[] { Line(-0.3f, 0.82f, 0.3f, 0.82f), Line(-0.24f, 0.8f, -0.24f, 0.62f, -0.66f, 0.15f, -0.6f, -0.45f, -0.3f, -0.85f, 0.3f, -0.85f, 0.6f, -0.45f, 0.66f, 0.15f, 0.24f, 0.62f, 0.24f, 0.8f),
            Ring(0, -0.16f, 0.15f), Line(0, 0.1f, 0, 0.24f), Line(0, -0.42f, 0, -0.56f), Line(0.26f, -0.16f, 0.4f, -0.16f), Line(-0.26f, -0.16f, -0.4f, -0.16f),
            Line(0.19f, 0.03f, 0.29f, 0.13f), Line(-0.19f, 0.03f, -0.29f, 0.13f), Line(0.19f, -0.35f, 0.29f, -0.45f), Line(-0.19f, -0.35f, -0.29f, -0.45f) },
        _ => throw new System.ArgumentException($"No rock painting '{name}'"),
    };

    private static ImageTexture Texture(string name)
    {
        if (Made.TryGetValue(name, out var made)) return made;
        var strokes = Strokes(name);
        var image = Image.CreateEmpty(Pixels, Pixels, true, Image.Format.Rgba8);
        for (int py = 0; py < Pixels; py++)
            for (int px = 0; px < Pixels; px++)
            {
                var p = new Vector2(px + 0.5f, Pixels - py - 0.5f) / Pixels * 2 - Vector2.One;
                float d = 9;
                foreach (var stroke in strokes)
                    for (int i = 0; i + 1 < stroke.Length; i++)
                        d = Mathf.Min(d, p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, stroke[i], stroke[i + 1])));
                float brush = (name switch { "sunjar" => 0.045f, "climb" or "spring" or "descent" => 0.055f, _ => Brush }) * (1 + 0.2f * Mathf.Sin(p.X * 23 + p.Y * 9) + 0.15f * Mathf.Sin(p.Y * 31 - p.X * 7));
                image.SetPixel(px, py, new Color(1, 1, 1, 1 - Mathf.SmoothStep(brush - 0.02f, brush + 0.02f, d)));
            }
        image.GenerateMipmaps();
        return Made[name] = ImageTexture.CreateFromImage(image);
    }

    private static Vector2[] Line(params float[] xy)
    {
        var points = new Vector2[xy.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
        return points;
    }

    private static Vector2[] Curve(int steps, System.Func<float, Vector2> at)
    {
        var points = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++) points[i] = at(i / (float)steps);
        return points;
    }

    private static Vector2[] Arc(float x, float y, float r, float from, float to) =>
        Curve(14, t => new Vector2(x, y) + Vector2.Right.Rotated(Mathf.Lerp(from, to, t)) * r);
    private static Vector2[] Ring(float x, float y, float r) => Arc(x, y, r, 0, Mathf.Tau);
    private static Vector2[] Wave(float y) => Curve(16, t => new Vector2(t * 1.5f - 0.75f, y + 0.14f * Mathf.Sin(t * Mathf.Tau * 1.5f)));
    private static Vector2[][] ThornRing()
    {
        var strokes = new List<Vector2[]> { Ring(0, 0, 0.62f), Curve(12, t => new Vector2(t * 0.7f - 0.35f, 0.14f + 0.08f * Mathf.Sin(t * Mathf.Tau * 1.5f))), Curve(12, t => new Vector2(t * 0.7f - 0.35f, -0.16f + 0.08f * Mathf.Sin(t * Mathf.Tau * 1.5f))) };
        for (int i = 0; i < 12; i++) strokes.Add(new[] { Vector2.Right.Rotated(i * Mathf.Tau / 12) * 0.62f, Vector2.Right.Rotated(i * Mathf.Tau / 12) * 0.9f });
        return strokes.ToArray();
    }
    private static Vector2[] Spiral() => Curve(40, t => Vector2.Right.Rotated(t * Mathf.Tau * 2.4f) * (0.08f + 0.7f * t));
}
