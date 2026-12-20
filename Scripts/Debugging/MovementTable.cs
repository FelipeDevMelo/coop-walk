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
    /// <summary>A jump's air time may grow a little: the float at the top is the point of the new arc.</summary>
    private const float JumpAirTolerance = 0.08f;

    /// <summary>What the levels were built around: jump height, flight height, air seconds of a full flight, flight reach (m).</summary>
    private static readonly System.Collections.Generic.Dictionary<FairyType, (float Jump, float JumpAir, float Fly, float Air, float Reach)> Baseline = new()
    {
        [FairyType.Heavy] = (0.95f, 0.60f, 2.12f, 2.32f, 11.6f),
        [FairyType.Small] = (1.28f, 0.70f, 1.28f, 1.18f, 7.1f),
        [FairyType.Swift] = (1.88f, 0.85f, 4.23f, 3.50f, 31.5f),
        [FairyType.Lantern] = (1.28f, 0.70f, 4.18f, 4.00f, 24.0f),
    };

    public static void Run()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var type = (FairyType)i;
            var stats = FairyCatalog.Get(type);
            var (jump, jumpAir) = Simulate(stats, flying: false);
            var (fly, air) = Simulate(stats, flying: true);
            float reach = air * stats.Speed;
            GD.Print($"Movement table: {stats.DisplayName,-8} jump {jump:0.00} m, {jumpAir:0.00} s | flight {fly:0.00} m, {air:0.00} s, reach {reach:0.0} m");
            float hop = Tap(stats);
            GD.Print($"Movement table: {stats.DisplayName} tap hop {hop:0.00} m");
            GD.Print($"Movement table: {stats.DisplayName} tap hops lower than a full jump, never to nothing {(hop >= jump * 0.3f && hop <= jump * 0.8f ? "ok" : "FAILED")}");
            var b = Baseline[type];
            bool ok = Near(jump, b.Jump) && Near(jumpAir, b.JumpAir, JumpAirTolerance) && Near(fly, b.Fly) && Near(air, b.Air) && Near(reach, b.Reach);
            GD.Print($"Movement table: {stats.DisplayName} stays within 5 % of the level figures {(ok ? "ok" : "FAILED")}");
        }
    }

    private static bool Near(float value, float expected, float tolerance = Tolerance) => Mathf.Abs(value - expected) <= Mathf.Max(0.02f, expected * tolerance);

    /// <summary>The height of a jump whose button goes up after a tenth of a second.</summary>
    private static float Tap(FairyStats stats)
    {
        var flight = new FairyFlight();
        float energy = 0, y = 0, vel = 0, top = 0;
        bool grounded = true;
        for (int frame = 0; frame < 60 * 5; frame++)
        {
            vel = flight.Step(stats, grounded, y, vel, jumpHeld: frame < 6, jumpPressed: frame == 0, true, true, ref energy, Dt);
            y += vel * Dt;
            grounded = y <= 0 && vel <= 0;
            if (grounded) { y = 0; if (frame > 5) break; }
            top = Mathf.Max(top, y);
        }
        return top;
    }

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
