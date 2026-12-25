using Godot;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The ground of the first level: an overlook, a valley, a canyon and a plateau, all from one height
/// function so the mesh, its collision and everything placed on it agree. North is -Z.
/// </summary>
public static class Terrain
{
    public const float OverlookHeight = 26f;
    /// <summary>The far side of the canyon is higher than any fairy can fly from the near side.</summary>
    public const float FarShelf = 10f;
    /// <summary>The plateau, above the far shelf.</summary>
    public const float PlateauHeight = 12f;
    public const float CanyonSouth = -101f, CanyonNorth = -117f;
    /// <summary>Where the trail meets the hub's root gate when the level is part of the forest.</summary>
    public static readonly Vector2 HubGate = new(0, 11.5f);
    public static readonly Vector2 Pond = new(4.6f, -80f);
    /// <summary>Where the colossus stands on the trail; the ground is flat under its thorn steps.</summary>
    public static readonly Vector2 ColossusFoot = new(PathX(-255f), -255f);
    /// <summary>The cliff between the shelf and the plateau stands on this line (see <see cref="Cliff"/>).</summary>
    public const float CliffZ = -150f;
    /// <summary>The palisade across the plateau, and its gate on the trail.</summary>
    public const float PalisadeZ = -205f;
    public static readonly float GateX = PathX(PalisadeZ);
    // Level ground for the puzzles at the cliff's foot and in front of the gate
    private static readonly Vector2 CliffFoot = new(18f, -143f), GateYard = new(GateX, -199f);
    private const float PondRadius = 7f;
    private const float CanyonDepth = 45f;

    public static float PathX(float z) => Mathf.Sin(z * 0.035f) * 22f;

    public static float Height(float x, float z)
    {
        float h = OverlookHeight * Mathf.SmoothStep(-55f, 0f, z);
        if (z <= CanyonNorth) h += FarShelf;
        h += PlateauHeight * (1f - Mathf.SmoothStep(-156f, -150f, z));
        if (z < CanyonSouth && z > CanyonNorth) h -= CanyonDepth;
        // Rolling ground, flattened along the trail and in a shallow bowl around the pond
        float rough = Mathf.SmoothStep(4f, 16f, Mathf.Abs(x - PathX(z)));
        float pond = new Vector2(x, z).DistanceTo(Pond);
        rough *= Mathf.SmoothStep(PondRadius, PondRadius + 5f, pond);
        rough *= Mathf.SmoothStep(6f, 14f, new Vector2(x, z).DistanceTo(HubGate)); // level with the hub's floor
        rough *= Mathf.SmoothStep(14f, 22f, new Vector2(x, z).DistanceTo(ColossusFoot)); // the first thorn step is one jump up
        rough *= Mathf.SmoothStep(20f, 28f, new Vector2(x, z).DistanceTo(CliffFoot));
        rough *= Mathf.SmoothStep(16f, 24f, new Vector2(x, z).DistanceTo(GateYard));
        rough *= Mathf.SmoothStep(19f, 27f, new Vector2(x, z).DistanceTo(Lajedo.Center));
        rough *= Mathf.SmoothStep(17f, 25f, new Vector2(x, z).DistanceTo(Spring.Center));
        rough *= Mathf.SmoothStep(8f, 14f, new Vector2(x, z).DistanceTo(CaveLoft.Center));
        rough *= Mathf.SmoothStep(8f, 16f, FallenCactus.Away(x, z));
        rough *= Mathf.SmoothStep(13f, 20f, new Vector2(x, z).DistanceTo(OldMandacaru.Center));
        h -= 0.6f * (1f - Mathf.SmoothStep(PondRadius - 2f, PondRadius, pond));
        return h + rough * (Mathf.Sin(x * 0.11f) + Mathf.Cos(z * 0.09f + x * 0.05f));
    }

    public static Vector3 On(float x, float z) => new(x, Height(x, z), z);
    public static Vector3 OnPath(float z) => On(PathX(z), z);

    /// <param name="southEdge">The ground stops here (the hub takes over when the level is part of the forest).</param>
    public static void Build(Node level, StandardMaterial3D material, int southEdge = 46)
    {
        var random = new RandomNumberGenerator { Seed = 7 };
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetSmoothGroup(uint.MaxValue);
        for (int gz = -320; gz < southEdge; gz += 2)
            for (int gx = -160; gx < 160; gx += 2)
            {
                if (PaintedCave.Cuts(gx, gz)) continue; // the mouth of the cave, which brings its own rock
                float away = Mathf.Min(Mathf.Abs(gx + 1 - PathX(gz)), Detours.Distance(gx + 1, gz + 1) + 0.6f);
                float trail = 1f - Mathf.SmoothStep(1.8f, 3.6f, away);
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
