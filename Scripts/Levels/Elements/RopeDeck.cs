using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// The physics of a rope bridge: a chain of points held apart by the ropes, which hangs, swings, dips under
/// whoever stands on it and carries the wobble along. No Godot body: <see cref="SwingBridge"/> steps it and moves
/// its planks along. Local space of the hinge: the deck runs along +Z, down is -Y.
/// </summary>
public sealed class RopeDeck
{
    private const float Gravity = 14f;
    private const float Drag = 1.3f;
    private const int Substeps = 2, Rounds = 24;
    // Three points in a row never fold sharper than this (planks are stiff, and side by side)
    private const float Straightest = 1.93f;
    private const float RollStiffness = 34f, RollDamping = 3.5f, RollShare = 40f, RollPerLoad = 1.7f;

    public readonly int Segments;
    /// <summary>The joints between the segments, from the hinge to the loose end.</summary>
    public readonly Vector3[] Points;
    /// <summary>How far each joint leans to a side, in radians: positive lifts its +X edge.</summary>
    public readonly float[] Roll;

    private readonly Vector3[] _velocity, _before;
    private readonly float[] _rollSpeed, _load, _twist;
    private readonly float _farLip, _shore, _shoreHeight;

    /// <param name="farLip">How far from the hinge the rock under it ends, and the drop begins.</param>
    /// <param name="shore">Where the ground on the other side begins, and how high it is.</param>
    public RopeDeck(int segments, float farLip, float shore, float shoreHeight)
    {
        (Segments, _farLip, _shore, _shoreHeight) = (segments, farLip, shore, shoreHeight);
        int n = segments + 1;
        (Points, _velocity, _before) = (new Vector3[n], new Vector3[n], new Vector3[n]);
        (Roll, _rollSpeed, _load, _twist) = (new float[n], new float[n], new float[n], new float[n]);
    }

    /// <summary>Straight from the hinge to a point, at rest.</summary>
    public void Lay(Vector3 end)
    {
        for (int i = 0; i <= Segments; i++)
        {
            Points[i] = end * i / Segments;
            _velocity[i] = Vector3.Zero;
            Roll[i] = _rollSpeed[i] = 0;
        }
    }

    /// <summary>Weight on the deck for the next step (1 is the weight of one segment), and how far off its middle.</summary>
    public void Press(float s, float side, float weight)
    {
        var (i, t) = At(s);
        Add(i, 1 - t);
        Add(i + 1, t);
        void Add(int k, float share)
        {
            _load[k] += weight * share;
            _twist[k] -= weight * share * side;
        }
    }

    /// <summary>A jolt, downward for a negative speed (someone landing on it).</summary>
    public void Kick(float s, float speed)
    {
        var (i, t) = At(s);
        _velocity[i].Y += speed * (1 - t);
        _velocity[i + 1].Y += speed * t;
    }

    private (int, float) At(float s)
    {
        float along = Mathf.Clamp(s, 0, 1) * Segments;
        int i = Mathf.Min((int)along, Segments - 1);
        return (i, along - i);
    }

    /// <param name="length">Rope from end to end.</param>
    /// <param name="end">Where the loose end is held, or null when nothing holds it.</param>
    /// <param name="wind">Push to the side.</param>
    public void Step(float dt, float length, Vector3? end, float wind)
    {
        float h = dt / Substeps, piece = length / Segments;
        var from = Points[Segments];
        for (int k = 1; k <= Substeps; k++)
        {
            for (int i = 1; i <= Segments; i++)
            {
                _before[i] = Points[i];
                _velocity[i] += new Vector3(wind, -Gravity * (1 + _load[i]), 0) * h;
                _velocity[i] *= 1 - Drag * h;
                Points[i] += _velocity[i] * h;
            }
            if (end.HasValue) Points[Segments] = from.Lerp(end.Value, k / (float)Substeps);
            for (int round = 0; round < Rounds; round++) Hold(piece, end.HasValue);
            for (int i = 1; i <= Segments; i++) _velocity[i] = (Points[i] - _before[i]) / h;
        }
        Lean(dt);
        System.Array.Clear(_load);
        System.Array.Clear(_twist);
    }

    private void Hold(float piece, bool pinned)
    {
        for (int i = 0; i < Segments; i++) Apart(i, i + 1, piece, pinned, onlyPush: false);
        for (int i = Segments - 1; i >= 0; i--) Apart(i, i + 1, piece, pinned, onlyPush: false);
        for (int i = 0; i < Segments - 1; i++) Apart(i, i + 2, piece * Straightest, pinned, onlyPush: true);
        int last = pinned ? Segments - 1 : Segments;
        for (int i = 1; i <= last; i++)
        {
            ref var p = ref Points[i];
            if (p.Z > _shore) p.Y = Mathf.Max(p.Y, _shoreHeight);
            // The rock under the hinge leans out a little as it goes down
            else if (p.Y < -0.1f) p.Z = Mathf.Max(p.Z, _farLip - p.Y * 0.055f);
        }
    }

    private void Apart(int a, int b, float distance, bool pinned, bool onlyPush)
    {
        var between = Points[b] - Points[a];
        float now = between.Length();
        if (now < 0.0001f || onlyPush && now >= distance) return;
        float wa = a == 0 ? 0 : 1, wb = pinned && b == Segments ? 0 : 1;
        if (wa + wb == 0) return;
        var fix = between * ((now - distance) / now / (wa + wb));
        Points[a] += fix * wa;
        Points[b] -= fix * wb;
    }

    private void Lean(float dt)
    {
        for (int i = 1; i < Segments; i++)
        {
            float neighbours = (Roll[i - 1] + Roll[i + 1]) / 2 - Roll[i];
            _rollSpeed[i] += (_twist[i] * RollPerLoad - _velocity[i].X * 0.8f - Roll[i] * RollStiffness + neighbours * RollShare - _rollSpeed[i] * RollDamping) * dt;
        }
        for (int i = 1; i < Segments; i++) Roll[i] = Mathf.Clamp(Roll[i] + _rollSpeed[i] * dt, -0.3f, 0.3f);
        Roll[Segments] = 0; // it lies on the ground, or hangs free
    }

    /// <summary>The middle of the deck at a fraction of its length from the hinge.</summary>
    public Vector3 Point(float s)
    {
        var (i, t) = At(s);
        return Points[i].Lerp(Points[i + 1], t);
    }

    /// <summary>Where a point is over the deck: how far along (0 to 1), to which side, and how high above it.</summary>
    public (float S, float Side, float Above) Over(Vector3 point)
    {
        float best = float.MaxValue, s = 0;
        for (int i = 0; i < Segments; i++)
        {
            var a = Points[i];
            var along = Points[i + 1] - a;
            float t = Mathf.Clamp((point - a).Dot(along) / Mathf.Max(along.LengthSquared(), 0.0001f), 0, 1);
            float away = point.DistanceSquaredTo(a + along * t);
            if (away >= best) continue;
            best = away;
            s = (i + t) / Segments;
        }
        var on = Point(s);
        return (s, point.X - on.X, point.Y - on.Y);
    }

    /// <summary>The frame of the deck along a stretch: Z along it, X across, Y up from the planks.</summary>
    public static Basis Frame(Vector3 along, float roll)
    {
        var z = along.Normalized();
        var x = (Vector3.Right - z * z.X).Normalized(); // the deck never runs sideways
        return new Basis(x, z.Cross(x), z).Rotated(z, roll);
    }
}
