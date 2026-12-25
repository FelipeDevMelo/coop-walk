using Godot;
using System.Linq;
using CoopWalk.Levels.Art;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Levels;

/// <summary>
/// The way down to the <see cref="RootHall"/>: a hole in the hub's ground between two great roots of the Mother
/// Tree, in the middle of the four seed beds, and a sloping tunnel. Its lid is the ground itself, until
/// all four ancient seeds are planted. A vein of root runs to it from each bed and lights with its seed.
/// </summary>
public static class RootPassage
{
    public const float HalfWide = 1.9f, North = 20.3f, South = 25.1f;
    private const float Slope = 0.75f, Head = 3.6f, Lid = 0.4f;
    private const float Middle = (North + South) / 2;

    /// <summary>Whether the hub's ground is open here (its collision, and what grows on it).</summary>
    public static bool Near(float x, float z, float margin) => Mathf.Abs(x) < HalfWide + margin && z > North - margin && z < South + margin;

    private static float Floor(float z) => Mathf.Max(RootHall.Floor, -Slope * Mathf.Max(0, z - North));

    public static void Build(Node level, MeshInstance3D ground)
    {
        var lid = new RootLid
        {
            Name = "RootLid", Position = new Vector3(0, -Lid, Middle), Size = new Vector3(HalfWide * 2, Lid, South - North), StaysOpen = true, Secret = true,
            Triggers = new() { "../CaveSeedBed", "../LajedoSeedBed", "../SpringSeedBed", "../FallenSeedBed" },
        };
        if (ground != null) lid.Earth = Cut(ground);
        level.AddChild(lid);
        BuildTunnel(level);

        foreach (float side in new[] { -1f, 1f })
        {
            Vein(level, side < 0 ? "LajedoSeedBed" : "CaveSeedBed", new(side * 6f, 0, 23.1f), new(side * 5f, 0, 22.5f), new(side * 3.6f, 0, 23f), new(side * 2.2f, 0, 22.9f));
            Vein(level, side < 0 ? "FallenSeedBed" : "SpringSeedBed", new(side * 11.1f, 0, 27f), new(side * 9.6f, 0, 24f), new(side * 7.4f, 0, 21.6f), new(side * 4.6f, 0, 20.9f), new(side * 2.2f, 0, 21.6f));
        }
    }

    private static void Vein(Node level, string bed, params Vector3[] points) =>
        level.AddChild(new RootVein { Name = bed + "Vein", Bed = $"../{bed}", Water = "../RootWater", Points = points });

    private static void BuildTunnel(Node level)
    {
        const float end = RootHall.MouthZ + 0.7f, step = 0.5f;
        int rows = Mathf.CeilToInt((end - North) / step);
        float Z(int j) => Mathf.Lerp(North, end, j / (float)rows);
        float Top(float z) => z < South ? 0 : Mathf.Min(-0.5f, Floor(z) + Head);
        var clay = Organic.Clay();
        float Shade(int j, int k) => 0.82f + 0.14f * Mathf.Sin(j * 1.3f + k * 2.1f);
        PaintedCave.Shaped(level, "RootRamp", Organic.Sheet(rows, 6, (j, k) => new Vector3(Mathf.Lerp(HalfWide + 0.2f, -HalfWide - 0.2f, k / 6f), Floor(Z(j)), Z(j)), Shade), clay, Vector3.Zero);
        foreach (float side in new[] { -1f, 1f })
            PaintedCave.Shaped(level, side < 0 ? "RootTunnelWest" : "RootTunnelEast", Organic.Sheet(rows, 6, (j, k) =>
            {
                float t = (side < 0 ? k : 6 - k) / 6f, z = Z(j), low = Floor(z) - 0.4f, lump = 0.14f * Mathf.Sin(j * 0.9f + k * 1.7f) * Mathf.Sin(t * Mathf.Pi);
                return new Vector3(side * (HalfWide + 0.12f + lump), Mathf.Lerp(low, Top(z), t), z);
            }, Shade), clay, Vector3.Zero);
        int from = Enumerable.Range(0, rows).First(j => Z(j) >= South - step);
        PaintedCave.Shaped(level, "RootTunnelRoof", Organic.Sheet(rows - from, 8, (j, k) =>
        {
            float t = k / 8f * 2 - 1, z = Z(j + from);
            return new Vector3(t * (HalfWide + 0.2f), Mathf.Min(-0.45f, Top(z) + 0.5f * (1 - t * t)), z);
        }, Shade), clay, Vector3.Zero);

        // Roots across the slope, to climb by, and lamps of sap
        var bark = Organic.Bark();
        for (int i = 0; i < 15; i++)
        {
            float z = North + 1 + i * 1.02f, lean = 0.3f * Mathf.Sin(i * 2.1f);
            Organic.Add(level, Organic.Limb(new Vector3[] { new(-HalfWide - 0.2f, Floor(z - lean) + 0.15f, z - lean), new(-0.6f, Floor(z) - 0.02f, z), new(0.7f, Floor(z + lean) - 0.02f, z + lean * 0.6f), new(HalfWide + 0.2f, Floor(z + lean) + 0.15f, z + lean) }, 0.13f, 0.1f, i, 6), bark);
        }
        var sap = new StandardMaterial3D { AlbedoColor = new Color("8CFF8A"), EmissionEnabled = true, Emission = new Color("8CFF8A"), EmissionEnergyMultiplier = 0.8f };
        foreach (float side in new[] { -1f, 1f })
            Organic.Add(level, Organic.Limb(Enumerable.Range(0, 7).Select(i => new Vector3(side * (HalfWide - 0.02f), Floor(North + 1.5f + i * 2.4f) + 1.5f + 0.3f * Mathf.Sin(i * 1.7f + side), North + 1.5f + i * 2.4f)).ToArray(), 0.09f, 0.05f, side, 6), sap);
        for (int i = 0; i < 3; i++)
            level.AddChild(new OmniLight3D { Position = new Vector3(0, Floor(23 + i * 5) + 2.2f, 23 + i * 5), LightColor = new Color("B8FFA8"), LightEnergy = 4f, OmniRange = 8f });
    }

    /// <summary>Takes the triangles over the hole out of the hub's ground; they come back as the lid's own piece.</summary>
    private static MeshInstance3D Cut(MeshInstance3D ground)
    {
        var (rest, piece) = (new ArrayMesh(), new ArrayMesh());
        var paints = Enumerable.Range(0, ground.Mesh.GetSurfaceCount()).Select(ground.GetSurfaceOverrideMaterial).ToArray();
        var (restPaints, piecePaints) = (new System.Collections.Generic.List<Material>(), new System.Collections.Generic.List<Material>());
        for (int s = 0; s < paints.Length; s++)
        {
            var arrays = ground.Mesh.SurfaceGetArrays(s);
            var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var parts = index.Chunk(3).ToLookup(t =>
            {
                var at = ground.GlobalTransform * ((points[t[0]] + points[t[1]] + points[t[2]]) / 3);
                return Near(at.X, at.Z, 0.25f);
            });
            foreach (var (mesh, inside, list) in new[] { (rest, false, restPaints), (piece, true, piecePaints) })
            {
                var some = parts[inside].SelectMany(t => t).ToArray();
                if (some.Length == 0) continue;
                arrays[(int)Mesh.ArrayType.Index] = some;
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                list.Add(paints[s]);
            }
        }
        var earth = new MeshInstance3D { Name = "HubGroundPiece", Mesh = piece };
        ground.GetParent().AddChild(earth);
        earth.Transform = ground.Transform;
        ground.Mesh = rest;
        for (int i = 0; i < restPaints.Count; i++) ground.SetSurfaceOverrideMaterial(i, restPaints[i]);
        for (int i = 0; i < piecePaints.Count; i++) earth.SetSurfaceOverrideMaterial(i, piecePaints[i]);
        return earth;
    }
}
