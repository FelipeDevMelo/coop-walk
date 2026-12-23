using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>A door of giant thorny branches grown across the way; opening, they draw back into the ground.</summary>
public partial class BrambleGate : Door
{
    protected override void Build()
    {
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Size }, Position = new Vector3(0, Size.Y / 2, 0) });
        var bark = Organic.Paint("6A4436", "8A6A50");
        var random = new RandomNumberGenerator { Seed = 31 };
        const int count = 13;
        for (int i = 0; i < count; i++)
        {
            // Each one leaves the ground, leans over to the other side and curls
            float x = Mathf.Lerp(-0.5f, 0.5f, i / (count - 1f)) * Size.X;
            float lean = (i % 2 == 0 ? 1 : -1) * random.RandfRange(1.2f, 3.2f), z = (i % 3 - 1) * 0.4f;
            float top = Size.Y * random.RandfRange(0.75f, 1f), half = Size.X / 2;
            Vector3 P(float side, float up) => new(Mathf.Clamp(x + lean * side, -half, half), top * up, z + random.RandfRange(-0.25f, 0.25f));
            var points = new[] { P(0, -0.1f), P(0.7f, 0.25f), P(0.2f, 0.55f), P(1f, 0.85f), P(1.4f, 1f) };
            Organic.Add(this, Organic.Limb(points, 0.42f, 0.08f, i), bark);
            for (int s = 1; s < 4; s++)
            {
                var way = new Vector3(random.RandfRange(-1f, 1f), 0.5f, random.RandfRange(0.4f, 1f)).Normalized();
                Organic.Add(this, Organic.Limb(new[] { points[s], points[s] + way * 0.5f, points[s] + way * 0.9f + Vector3.Up * 0.12f }, 0.16f, 0.01f, i, 5), bark);
            }
        }
    }
}
