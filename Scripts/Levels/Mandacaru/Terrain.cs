using Godot;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The ground of the first level: an overlook, a valley, a canyon and a plateau, all from one height
/// function so the mesh, its collision and everything placed on it agree. North is -Z.
/// </summary>
public static class Terrain
{
    public const float OverlookHeight = 26f;
    public const float PlateauHeight = 12f;
    public const float CanyonSouth = -103f, CanyonNorth = -123f;
    private const float CanyonDepth = 45f;

    public static float PathX(float z) => Mathf.Sin(z * 0.035f) * 22f;

    public static float Height(float x, float z)
    {
        float h = OverlookHeight * Mathf.SmoothStep(-70f, -12f, z);
        h += PlateauHeight * (1f - Mathf.SmoothStep(-156f, -150f, z));
        if (z < CanyonSouth && z > CanyonNorth) h -= CanyonDepth;
        // Rolling ground, flattened along the trail so it stays easy to walk
        float rough = Mathf.SmoothStep(4f, 16f, Mathf.Abs(x - PathX(z)));
        return h + rough * (Mathf.Sin(x * 0.11f) + Mathf.Cos(z * 0.09f + x * 0.05f));
    }

    public static Vector3 On(float x, float z) => new(x, Height(x, z), z);
    public static Vector3 OnPath(float z) => On(PathX(z), z);

    public static void Build(Node level, StandardMaterial3D material)
    {
        var random = new RandomNumberGenerator { Seed = 7 };
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetSmoothGroup(uint.MaxValue);
        for (int gz = -320; gz < 46; gz += 2)
            for (int gx = -160; gx < 160; gx += 2)
            {
                float trail = 1f - Mathf.SmoothStep(1.8f, 3.6f, Mathf.Abs(gx + 1 - PathX(gz)));
                float shade = Mathf.Lerp(0.72f, 1f, trail) * random.RandfRange(0.9f, 1f);
                void Corner(int dx, int dz)
                {
                    tool.SetColor(new Color(shade, shade, shade));
                    tool.AddVertex(On(gx + dx, gz + dz));
                }
                Corner(0, 0); Corner(2, 0); Corner(0, 2);
                Corner(2, 0); Corner(2, 2); Corner(0, 2);
            }
        tool.GenerateNormals();
        var mesh = tool.Commit();
        material.VertexColorUseAsAlbedo = true;
        level.AddChild(new MeshInstance3D { Name = "GroundMesh", Mesh = mesh, MaterialOverride = material });

        var body = new StaticBody3D { Name = "Ground", CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        var shape = mesh.CreateTrimeshShape();
        shape.BackfaceCollision = true;
        body.AddChild(new CollisionShape3D { Shape = shape });
        level.AddChild(body);
    }
}
