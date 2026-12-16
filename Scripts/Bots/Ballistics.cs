using Godot;

namespace CoopWalk.Bots;

/// <summary>
/// The throw a bot Heavy works out by eye: the launch velocity that lands a projectile on a point,
/// within her throw strength. Players get no trajectory preview, and neither does she: the mind
/// adds an error that shrinks as she learns from each miss.
/// </summary>
public static class Ballistics
{
    public const float Gravity = 20f; // stones and thrown fairies fall with the same gravity
    public const float MinSpeed = 10f;
    public const float MaxSpeed = 24f;
    private const float SpeedMargin = 1.08f;

    /// <summary>A lofted throw from <paramref name="from"/> landing on <paramref name="to"/>, or null when out of reach.</summary>
    public static Vector3? Solve(Vector3 from, Vector3 to)
    {
        var flat = new Vector3(to.X - from.X, 0, to.Z - from.Z);
        float x = flat.Length();
        float y = to.Y - from.Y;
        if (x < 0.5f) return null;
        // The slowest throw that still gets there, a little faster to be safe
        float minSquared = Gravity * (y + Mathf.Sqrt(y * y + x * x));
        float speed = Mathf.Max(MinSpeed, Mathf.Sqrt(minSquared) * SpeedMargin);
        if (speed > MaxSpeed) return null;
        float s2 = speed * speed;
        float disc = s2 * s2 - Gravity * (Gravity * x * x + 2 * y * s2);
        if (disc < 0) return null;
        // The higher of the two arcs clears the low screens in front of jars and lands from above
        float angle = Mathf.Atan((s2 + Mathf.Sqrt(disc)) / (Gravity * x));
        return flat / x * Mathf.Cos(angle) * speed + Vector3.Up * Mathf.Sin(angle) * speed;
    }

    /// <summary>The same throw with a human error: off in strength and direction by up to <paramref name="error"/>.</summary>
    public static Vector3 WithError(Vector3 velocity, float error, RandomNumberGenerator rng)
    {
        if (error <= 0) return velocity;
        var turned = velocity.Rotated(Vector3.Up, rng.RandfRange(-1f, 1f) * error * 0.35f);
        // The range grows with the square of the speed: half the error in strength misses by about the error
        return turned * (1f + rng.RandfRange(-1f, 1f) * error * 0.5f);
    }
}
