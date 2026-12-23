using Godot;
using CoopWalk.Levels.Art;
using System.Collections.Generic;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A way up that is not there yet: a door that opens upward. Closed, giant roots lie buried with only
/// their backs showing; open, they arch out of the ground one after the other, a winding climb. Origin at
/// the middle of its footprint, on the floor; it climbs toward local -Z. <see cref="Door.Size"/> is the
/// footprint and the height it reaches, and must end against the ledge it leads to.
/// </summary>
public partial class RootStair : Door
{
    private const float Showing = 0.06f, Thickness = 0.62f;
    private const double RiseSeconds = 1.6, StaggerSeconds = 0.12;

    [Export] public int Steps { get; set; } = 16;
    /// <summary>How far the climb winds to each side of a straight line.</summary>
    [Export] public float Winding { get; set; } = 1.4f;

    private readonly List<AnimatableBody3D> _roots = new();
    private Node3D _long;
    private Tween _rise;

    private Vector3 Sunk => Vector3.Down * (Size.Y + 3);
    private float StepRise => Size.Y / Steps;
    private float StepDepth => Size.Z / Steps;
    private float PathWidth => Size.X - Winding * 2;

    public override Vector3[] WalkableWhenOpen
    {
        get
        {
            // A ramp over the steps: each is too high for the bot map, but bots hop up what blocks them
            float half = PathWidth / 2;
            var faces = new List<Vector3>();
            for (int i = 0; i < Steps; i++)
            {
                Vector3 near = Middle(i - 0.5f) with { Y = i * StepRise }, far = Middle(i + 0.5f) with { Y = (i + 1) * StepRise };
                Vector3 a = near + Vector3.Left * half, b = near + Vector3.Right * half, c = far + Vector3.Right * half, d = far + Vector3.Left * half;
                faces.AddRange(new[] { a, d, c, a, c, b }); // clockwise from above, which is what the bake calls a floor
            }
            return faces.ToArray();
        }
    }

    protected override void Build()
    {
        var bark = Organic.Bark();
        var earth = Organic.Paint("33241F", "6B4A35");
        var random = new RandomNumberGenerator { Seed = 77 };
        for (int i = 0; i < Steps; i++)
        {
            float buried = (i + 1) * StepRise + 1.5f;
            var root = new AnimatableBody3D { Name = $"Step{i}", SyncToPhysics = false, Position = At(i, up: false) };
            root.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(PathWidth, buried, StepDepth) }, Position = new Vector3(0, -buried / 2, 0),
            });
            // Across the climb, dipping into the long roots at its sides; no two alike
            float half = PathWidth / 2, thick = Thickness * random.RandfRange(0.8f, 1.15f), skew = random.RandfRange(-0.4f, 0.4f);
            float R(float most) => random.RandfRange(-most, most);
            var points = new Vector3[]
            {
                new(-half - 0.9f, -thick - 0.9f, skew), new(-half * 0.8f, -thick - R(0.08f), skew * 0.7f), new(-half * 0.2f, -thick + 0.02f, R(0.15f)),
                new(half * 0.4f, -thick - 0.03f, -skew * 0.5f), new(half * 0.85f, -thick - 0.1f, -skew), new(half + 0.9f, -thick - 0.9f, -skew),
            };
            bool swap = i % 2 == 0;
            Organic.Add(root, Organic.Limb(points, thick * (swap ? 1.15f : 0.75f), thick * (swap ? 0.75f : 1.15f), i * 1.7f, 10), bark);
            // Packed earth and fine roots under it, so nothing shows through
            Organic.Add(root, new BoxMesh { Size = new Vector3(PathWidth - 0.5f, buried - 0.5f, StepDepth + 0.05f) }, earth, new Vector3(0, -buried / 2 - 0.45f, 0));
            AddChild(root);
            _roots.Add(root);
        }
        _long = new Node3D { Name = "LongRoots", Position = Sunk };
        AddChild(_long);
        foreach (int side in new[] { -1, 1 })
            for (int n = 0; n < 5; n++)
                Organic.Add(_long, LongRoot(side, n / 4f, random), bark);
    }

    /// <summary>One of the great roots running down from the ledge to the ground beside the steps, stacked from the bottom up.</summary>
    private ArrayMesh LongRoot(int side, float level, RandomNumberGenerator random)
    {
        const int count = 8;
        var points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (count - 1f), step = Mathf.Lerp(-1.5f, Steps - 0.5f, t);
            // The lower ones spread out more, like the foot of a tree
            float away = PathWidth / 2 + 0.25f + (1 - level) * 1.1f * (1 - t * 0.5f) + random.RandfRange(-0.25f, 0.35f);
            float height = (step + 1) * StepRise * Mathf.Lerp(0.12f, 1f, level) - 0.45f + random.RandfRange(-0.3f, 0.2f);
            points[i] = Middle(step) + new Vector3(side * away, height, 0);
        }
        points[0] += new Vector3(side * random.RandfRange(0.5f, 2.5f), -0.6f, random.RandfRange(0f, 2f));
        return Organic.Limb(points, random.RandfRange(0.3f, 0.5f), random.RandfRange(0.75f, 1.05f), side * 3 + level * 9, 10);
    }

    /// <summary>The middle of the climb at a step (or between two), on the floor.</summary>
    private Vector3 Middle(float step) =>
        new(Winding * Mathf.Sin((step + 0.5f) / Steps * Mathf.Tau * 0.9f), 0, Size.Z / 2 - (step + 0.5f) * StepDepth);

    /// <summary>Where the top of a step is.</summary>
    private Vector3 At(int i, bool up) => Middle(i) with { Y = up ? (i + 1) * StepRise : Showing };

    protected override void Animate()
    {
        _rise?.Kill();
        _rise = CreateTween().SetParallel().SetProcessMode(Tween.TweenProcessMode.Physics);
        for (int i = 0; i < _roots.Count; i++)
            _rise.TweenProperty(_roots[i], "position", At(i, Open), RiseSeconds)
                .SetTrans(Tween.TransitionType.Sine).SetDelay(i * StaggerSeconds);
        _rise.TweenProperty(_long, "position", Open ? Vector3.Zero : Sunk, RiseSeconds + Steps * StaggerSeconds).SetTrans(Tween.TransitionType.Sine);
    }
}
