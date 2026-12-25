using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>A door that plugs the end of a hollow cactus: a disc of dry flesh in rings, held by roots. It sinks to open.</summary>
public partial class CactusLid : Door
{
    protected override void Build()
    {
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Size }, Position = new Vector3(0, Size.Y / 2, 0) });
        var center = new Vector3(0, Size.Y / 2 - 0.1f, 0);
        float radius = Size.X * 0.62f;
        var flesh = new[] { Organic.Paint("8A7450", "A8986A"), Organic.Paint("6A5A3C", "8A7A50") };
        for (int i = 0; i < 5; i++)
        {
            // Rings of growth, each standing out a little more, on both sides
            float r = radius * (1 - i * 0.2f);
            var disc = Organic.Add(this, new CylinderMesh { TopRadius = r, BottomRadius = r, Height = Size.Z * (0.6f + i * 0.12f), RadialSegments = 26 }, flesh[i % 2], center);
            disc.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        }
        var bark = Organic.Bark();
        for (int i = 0; i < 6; i++)
            foreach (float face in new[] { -1f, 1f })
            {
                float a = i * Mathf.Tau / 6 + 0.3f * face;
                Vector3 P(float turn, float r, float lift) => center + new Vector3(Mathf.Cos(a + turn) * r, Mathf.Sin(a + turn) * r, face * (Size.Z * 0.42f + lift));
                Organic.Add(this, Organic.Limb(new[] { P(0, radius, 0), P(0.35f, radius * 0.7f, 0.12f), P(0.1f, radius * 0.4f, 0.16f), P(0.5f, radius * 0.12f, 0.14f) }, 0.2f, 0.07f, i, 6), bark);
            }
    }
}
