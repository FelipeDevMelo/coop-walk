using Godot;
using System;

namespace CoopWalk.Levels.Art;

/// <summary>
/// Grown shapes built in code: crooked roots, branches and thorns (tubes along a curve) and hollow
/// stumps, termite mounds and rock columns (uneven turned shells with a mouth). Looks only, with painted
/// vertex colors: collision stays simple and is the level's business.
/// </summary>
public static class Organic
{
    public static StandardMaterial3D Paint(string dying, string restored)
    {
        var material = new StandardMaterial3D { AlbedoColor = new Color(dying), Roughness = 1f, VertexColorUseAsAlbedo = true };
        ToonWorld.SetRestored(material, new Color(restored));
        return material;
    }

    public static StandardMaterial3D Bark() => Paint("4A382F", "8A6F58");
    public static StandardMaterial3D Rock() => Paint("5C5258", "A9A096");
    public static StandardMaterial3D Clay() => Paint("6B4634", "B5774E"); // termite earth

    public static MeshInstance3D Add(Node parent, Mesh mesh, Material material, Vector3 at = default, float yaw = 0)
    {
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at, Rotation = new Vector3(0, yaw, 0) };
        parent.AddChild(node);
        return node;
    }

    /// <summary>A gnarled limb through the given points, <paramref name="from"/> to <paramref name="to"/> thick; a <paramref name="taper"/> over 1 keeps it thick until near the end.</summary>
    public static ArrayMesh Limb(Vector3[] points, float from, float to, float seed = 0, int sides = 8, float taper = 1)
    {
        int rings = (points.Length - 1) * 5;
        var centers = new Vector3[rings + 1];
        for (int j = 0; j <= rings; j++)
        {
            float t = j / (float)rings * (points.Length - 1);
            int i = Mathf.Min((int)t, points.Length - 2);
            centers[j] = points[i].CubicInterpolate(points[i + 1], points[Math.Max(i - 1, 0)], points[Math.Min(i + 2, points.Length - 1)], t - i);
        }
        var side = Vector3.Zero;
        var frames = new (Vector3 Side, Vector3 Across)[rings + 1];
        for (int j = 0; j <= rings; j++)
        {
            var along = (centers[Math.Min(j + 1, rings)] - centers[Math.Max(j - 1, 0)]).Normalized();
            // Carried from ring to ring, so the tube does not twist
            if (j == 0) side = along.Cross(Mathf.Abs(along.Z) > 0.9f ? Vector3.Right : Vector3.Back);
            side = (side - along * side.Dot(along)).Normalized();
            frames[j] = (side, side.Cross(along));
        }
        return Grid(rings, sides, (j, k) =>
        {
            float t = j / (float)rings, a = Mathf.Tau * k / sides;
            float gnarl = 1 + 0.13f * Mathf.Sin(j * 1.3f + seed) + 0.1f * Mathf.Sin(a * 3 + seed + j * 0.35f);
            return centers[j] + (frames[j].Side * Mathf.Cos(a) + frames[j].Across * Mathf.Sin(a)) * Mathf.Lerp(from, to, Mathf.Pow(t, taper)) * gnarl;
        }, (j, k) => 0.8f + 0.25f * Mathf.Sin(k * 3f + seed + j * 0.35f));
    }

    /// <summary>
    /// An uneven upright shell. <paramref name="radius"/> gives its outline by height;
    /// <paramref name="open"/> (height, angle) says where its mouth is, and makes it hollow with a dark inside.
    /// </summary>
    public static ArrayMesh Shell(float height, Func<float, float> radius, float rough, float seed, Func<float, float, bool> open = null)
    {
        const int around = 36;
        const float wall = 0.28f;
        int rings = Mathf.CeilToInt(height / 0.3f);
        Vector3 At(int j, int k, float inward)
        {
            float y = height * j / rings, a = Mathf.Tau * k / around;
            float lumps = Mathf.Sin(a * 3 + y * 0.8f + seed) * 0.5f + Mathf.Sin(a * 7 - y * 1.9f + seed * 2) * 0.25f + Mathf.Sin(y * 2.6f + a * 2) * 0.25f;
            float r = Mathf.Max(0, radius(y) + rough * lumps - inward);
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }
        bool Gone(int j, int k) => j >= 0 && j < rings && open != null &&
                                   open(height * (j + 0.5f) / rings, Mathf.Tau * (Mathf.PosMod(k, around) + 0.5f) / around);
        using var tool = Begin();
        for (int j = 0; j < rings; j++)
            for (int k = 0; k < around; k++)
            {
                if (Gone(j, k)) continue;
                float shade = 0.85f + 0.18f * Mathf.Sin(j * 0.9f + Mathf.Sin(k * 0.7f + seed)) * Mathf.Sin(k * 1.1f);
                Vector3 a = At(j, k, 0), b = At(j + 1, k, 0), c = At(j + 1, k + 1, 0), d = At(j, k + 1, 0);
                Quad(tool, a, b, c, d, shade);
                if (open == null) continue;
                Vector3 a2 = At(j, k, wall), b2 = At(j + 1, k, wall), c2 = At(j + 1, k + 1, wall), d2 = At(j, k + 1, wall);
                Quad(tool, d2, c2, b2, a2, 0.4f);
                // The lip of the mouth, between the outside and the inside
                if (Gone(j, k + 1)) Quad(tool, d, c, c2, d2, 0.6f);
                if (Gone(j, k - 1)) Quad(tool, a2, b2, b, a, 0.6f);
                if (Gone(j + 1, k)) Quad(tool, b, b2, c2, c, 0.6f);
                if (Gone(j - 1, k)) Quad(tool, a2, a, d, d2, 0.6f);
            }
        return End(tool);
    }

    /// <summary>A closed-around grid of points, row by row.</summary>
    private static ArrayMesh Grid(int rows, int around, Func<int, int, Vector3> at, Func<int, int, float> shade)
    {
        using var tool = Begin();
        for (int j = 0; j < rows; j++)
            for (int k = 0; k < around; k++)
                Quad(tool, at(j, k), at(j + 1, k), at(j + 1, (k + 1) % around), at(j, (k + 1) % around), shade(j, k));
        return End(tool);
    }

    /// <summary>An open sheet of points (a rock face), its columns running left to right seen from the front; <paramref name="gone"/> leaves holes.</summary>
    public static ArrayMesh Sheet(int rows, int columns, Func<int, int, Vector3> at, Func<int, int, float> shade, Func<int, int, bool> gone = null)
    {
        using var tool = Begin();
        for (int j = 0; j < rows; j++)
            for (int k = 0; k < columns; k++)
                if (gone == null || !gone(j, k)) Quad(tool, at(j, k + 1), at(j + 1, k + 1), at(j + 1, k), at(j, k), shade(j, k));
        return End(tool);
    }

    private static SurfaceTool Begin()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetSmoothGroup(0);
        return tool;
    }

    private static void Quad(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float shade)
    {
        tool.SetColor(new Color(shade, shade, shade));
        foreach (var p in new[] { a, c, b, a, d, c }) tool.AddVertex(p);
    }

    private static ArrayMesh End(SurfaceTool tool)
    {
        tool.GenerateNormals();
        return tool.Commit();
    }
}
