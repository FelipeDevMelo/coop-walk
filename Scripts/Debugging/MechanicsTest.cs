using Godot;

namespace CoopWalk.Debugging;

/// <summary>
/// "--mechanics-test": feeds scripted inputs to the fairy mechanics and logs the outcome,
/// so tools/smoke-test.ps1 can guard timings that a headless session cannot act out.
/// </summary>
public static class MechanicsTest
{
    private const float Dt = 1f / 60f;

    public static void Run()
    {
        GD.Print($"Mechanics test: coyote jump {Verdict(JumpsAfterLedge(5) && !JumpsAfterLedge(12))}");
        GD.Print($"Mechanics test: buffered jump {Verdict(JumpsOnLanding(6) && !JumpsOnLanding(14))}");
        GD.Print($"Mechanics test: lingering platform {Verdict(PlatformLingersThenHides())}");
    }

    private static string Verdict(bool ok) => ok ? "ok" : "FAILED";

    /// <summary>Lights a platform, takes the light away and follows it until it is gone.</summary>
    private static bool PlatformLingersThenHides()
    {
        var platform = new HiddenPlatform();
        platform.SetLit(true, Dt);
        platform.SetLit(false, 0.5f);
        bool solid = platform.Revealed && !platform.Fading;
        platform.SetLit(false, 0.5f);
        bool blinking = platform.Revealed && platform.Fading;
        platform.SetLit(false, 0.6f);
        bool gone = !platform.Revealed && !platform.Fading;
        platform.Free();
        return solid && blinking && gone;
    }

    /// <summary>Walks off a ledge and presses jump some frames later.</summary>
    private static bool JumpsAfterLedge(int framesLate)
    {
        var flight = new FairyFlight();
        var stats = FairyCatalog.Get(FairyType.Swift);
        float energy = 0, vel = flight.Step(stats, true, 0, 0, false, false, true, false, ref energy, Dt);
        for (int i = 1; i < framesLate; i++)
            vel = flight.Step(stats, false, 0, vel, false, false, true, false, ref energy, Dt);
        return flight.Step(stats, false, 0, vel, true, true, true, false, ref energy, Dt) == FairyFlight.LaunchSpeed(stats);
    }

    /// <summary>Presses jump while falling, some frames before touching the ground.</summary>
    private static bool JumpsOnLanding(int framesEarly)
    {
        var flight = new FairyFlight();
        var stats = FairyCatalog.Get(FairyType.Swift);
        float energy = 0, vel = -5f;
        for (int i = 0; i < 20; i++)
            vel = flight.Step(stats, false, 1, vel, false, false, true, false, ref energy, Dt);
        for (int i = 0; i < framesEarly; i++)
            vel = flight.Step(stats, false, 1, vel, false, i == 0, true, false, ref energy, Dt);
        return flight.Step(stats, true, 0, vel, false, false, true, false, ref energy, Dt) == FairyFlight.LaunchSpeed(stats);
    }
}
