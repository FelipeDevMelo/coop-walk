using Godot;

namespace CoopWalk.Debugging;

/// <summary>
/// Runs each fairy's jump and flight through <see cref="FairyFlight"/> on flat ground and measures
/// what the levels depend on: the highest jump, the highest flight, the time in the air and the
/// ground covered by a flying jump. Logged as a table, and checked against the figures the levels
/// were built around, so retuning the feel cannot silently move a gap out of reach (or into it).
/// </summary>
public static class MovementTable
{
    private const float Dt = 1f / 60f;
    private const float Gravity = 20f; // FairyFlight's own
    private const float Tolerance = 0.05f;

    /// <summary>What the levels were built around: jump height, flight height, air seconds of a full flight, flight reach (m).</summary>
    private static readonly System.Collections.Generic.Dictionary<FairyType, (float Jump, float Fly, float Air, float Reach)> Baseline = new()
    {
        [FairyType.Heavy] = (0.95f, 2.12f, 2.32f, 11.6f),
        [FairyType.Small] = (1.28f, 1.28f, 1.18f, 7.1f),
        [FairyType.Swift] = (1.88f, 4.23f, 3.50f, 31.5f),
        [FairyType.Lantern] = (1.28f, 4.18f, 4.00f, 24.0f),
    };

    public static void Run()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var type = (FairyType)i;
            var stats = FairyCatalog.Get(type);
            var (jump, _) = Simulate(stats, flying: false);
            var (fly, air) = Simulate(stats, flying: true);
            float reach = air * stats.Speed;
            GD.Print($"Movement table: {stats.DisplayName,-8} jump {jump:0.00} m | flight {fly:0.00} m, {air:0.00} s, reach {reach:0.0} m");
            var b = Baseline[type];
            bool ok = Near(jump, b.Jump) && Near(fly, b.Fly) && Near(air, b.Air) && Near(reach, b.Reach);
            GD.Print($"Movement table: {stats.DisplayName} stays within 5 % of the level figures {(ok ? "ok" : "FAILED")}");
        }
    }

    private static bool Near(float value, float expected) => Mathf.Abs(value - expected) <= Mathf.Max(0.02f, expected * Tolerance);

    /// <summary>Highest point above the takeoff, and seconds until she lands again.</summary>
    private static (float Height, float Air) Simulate(FairyStats stats, bool flying)
    {
        var flight = new FairyFlight();
        float energy = stats.MaxEnergy, y = 0, vel = 0, top = 0, time = 0;
        bool grounded = true;
        for (int frame = 0; frame < 60 * 30; frame++)
        {
            // Press at once; to fly, let go for a frame in the air and hold again
            bool held = frame != 20 || !flying;
            bool pressed = frame == 0 || (flying && frame == 21);
            vel = flight.Step(stats, grounded, y, vel, held, pressed, true, true, ref energy, Dt);
            y += vel * Dt;
            grounded = y <= 0 && vel <= 0;
            if (grounded) { y = 0; if (frame > 5) break; }
            top = Mathf.Max(top, y);
            time += Dt;
        }
        return (top, time);
    }
}
