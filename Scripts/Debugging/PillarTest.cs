using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--pillar-test" (mandacaru or forest, hosting): the valley's chest pillar is for Ipe's lift, so no fairy may
/// fly onto it alone. Works out how high each one can still be after any distance, flying as well as
/// <see cref="FairyFlight"/> allows, and tries that from every spot around the pillar she can walk or
/// fly up to, on both sides of the canyon. Then Ipe really flies at it, from where a plain flight (jump and hold) gets highest.
/// </summary>
public partial class PillarTest : LevelOneTest
{
    private const float Dt = 1f / 60f;
    private const float Bin = 0.5f;       // metres of distance per entry of a reach table
    private const int Around = 90;        // how far from the pillar the ground is searched, in metres
    private const float Climb = 4.4f;     // more than any fairy rises in one flight
    private const float HalfWidth = 2.25f;
    private const int DashFrames = 12;    // Ipe's air dash: level, 22 m/s for 0.2 s
    private const float DashSpeed = 22f;

    protected override string Label => "Pillar test";
    protected override bool CanStart => Game.Levels.CurrentId is "mandacaru" or "forest" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        await Wait(1.5);
        var level = Game.Levels.CurrentId == "forest" ? Game.Levels.Current.GetNode("Mandacaru") : Game.Levels.Current;
        var top = level.GetNode<TreasureChest>("Chest").GlobalPosition;
        var ground = Ground(top, level is Node3D place ? place.GlobalPosition : Vector3.Zero);
        Report("the ground around the pillar is found", ground.Count > 8000);

        foreach (var fairy in Enum.GetValues<FairyType>())
        {
            var stats = FairyCatalog.Get(fairy);
            var (from, best) = Best(ground, top, stats, Reach(stats, dashes: fairy == FairyType.Swift));
            GD.Print($"{Label}: {stats.DisplayName} gets within {top.Y - best:0.0} m of the top, from {from}");
            Report($"{stats.DisplayName} cannot fly onto the pillar", best < top.Y);
        }

        await Become(FairyType.Swift);
        var plain = Table();
        Glide(Me.Stats, 13, 420, 420, 1000, plain);
        var (launch, _) = Best(ground, top, Me.Stats, plain);
        Place(Me, launch + Vector3.Up * 0.3f);
        await Wait(1);
        float highest = float.MinValue; // over the pillar's edge
        await Fly(top, 6, () => { Turn(top); if (Gap(Me.GlobalPosition, top, 0.4f) < 0.5f) highest = Mathf.Max(highest, Me.GlobalPosition.Y); });
        GD.Print($"{Label}: Swift flew from {launch} and ended at {Me.GlobalPosition}, {(highest > -999 ? $"{top.Y - highest:0.0} m under the top at the pillar" : "short of the pillar")}");
        Report("Swift's real flight does not end on the pillar", highest < top.Y);
        GetTree().Quit();
    }

    /// <summary>The takeoff that brings her highest to the pillar's edge, and that height.</summary>
    private static (Vector3 From, float Height) Best(List<Vector3> ground, Vector3 top, FairyStats stats, float[] reach)
    {
        var best = (From: Vector3.Zero, Height: float.MinValue);
        foreach (var spot in ground)
        {
            int bin = (int)(Gap(spot, top, 0.4f * stats.Scale) / Bin);
            if (bin >= 1 && bin < reach.Length && spot.Y + reach[bin] > best.Height) best = (spot, spot.Y + reach[bin]);
        }
        return best;
    }

    private static float[] Table()
    {
        var reach = new float[(int)(Around * 1.5f / Bin)];
        Array.Fill(reach, float.MinValue);
        return reach;
    }

    /// <summary>Distance left to fly before a body of this radius is over the pillar's edge.</summary>
    private static float Gap(Vector3 from, Vector3 top, float radius) => new Vector2(
        Mathf.Max(0, Mathf.Abs(from.X - top.X) - HalfWidth), Mathf.Max(0, Mathf.Abs(from.Z - top.Z) - HalfWidth)).Length() - radius;

    /// <summary>
    /// The highest solid point of every square metre around the pillar, as far as a fairy gets to it from the
    /// trail on either side of the canyon: the top of a bare trunk is nobody's takeoff.
    /// </summary>
    private List<Vector3> Ground(Vector3 top, Vector3 offset)
    {
        var spots = new Dictionary<Vector2I, Vector3>();
        var space = Me.GetWorld3D().DirectSpaceState;
        using var ray = new PhysicsRayQueryParameters3D { CollisionMask = 1 };
        ray.Exclude = new Godot.Collections.Array<Rid>(Game.Roster.All.Select(f => f.GetRid()));
        for (int x = -Around; x <= Around; x++)
            for (int z = -Around; z <= Around; z++)
            {
                var at = new Vector3(top.X + x, top.Y, top.Z + z);
                if (Gap(at, top, 0) < 1f) continue; // the pillar itself and its lip
                ray.From = at + Vector3.Up * 60;
                ray.To = at + Vector3.Down * 40;
                var hit = space.IntersectRay(ray);
                if (hit.Count > 0) spots[new(x, z)] = hit["position"].AsVector3();
            }

        var open = new Queue<Vector2I>();
        foreach (float z in new[] { -45f, Terrain.CanyonNorth - 5 })
        {
            var start = Terrain.OnPath(z) + offset - top;
            open.Enqueue(new(Mathf.RoundToInt(start.X), Mathf.RoundToInt(start.Z)));
        }
        var reached = new Dictionary<Vector2I, Vector3>();
        while (open.TryDequeue(out var cell))
        {
            if (!spots.TryGetValue(cell, out var at) || !reached.TryAdd(cell, at)) continue;
            foreach (var step in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down })
                if (spots.TryGetValue(cell + step, out var next) && next.Y - at.Y < Climb) open.Enqueue(cell + step);
        }
        return reached.Values.ToList();
    }

    /// <summary>
    /// The greatest height above takeoff a fairy can have at each distance. Tries flights in one or two
    /// bursts, begun and paused at different moments, with Ipe's dash anywhere in between.
    /// </summary>
    private static float[] Reach(FairyStats stats, bool dashes)
    {
        var reach = Table();
        for (int start = 8; start < 60; start += 6)
            for (int pause = start; pause < 260; pause += 12)
                for (int resume = pause; resume < 330; resume += 12)
                    for (int dash = dashes ? 20 : 1000; dash < (dashes ? 330 : 1001); dash += 24)
                        Glide(stats, start, pause, resume, dash, reach);
        // Whoever gets far can also slow down
        for (int i = reach.Length - 2; i >= 0; i--) reach[i] = Mathf.Max(reach[i], reach[i + 1]);
        return reach;
    }

    private static void Glide(FairyStats stats, int start, int pause, int resume, int dash, float[] reach)
    {
        var flight = new FairyFlight();
        float energy = stats.MaxEnergy, x = 0, y = 0, vel = 0;
        for (int frame = 0; frame < 420 && y > -25; frame++)
        {
            float speed = stats.Speed;
            if (frame >= dash && frame < dash + DashFrames) (vel, speed) = (0, DashSpeed);
            else
            {
                bool held = frame < start - 1 || (frame >= start && frame < pause) || frame >= resume;
                vel = flight.Step(stats, frame == 0, y, vel, held, frame == 0, true, true, ref energy, Dt);
            }
            y += vel * Dt;
            x += speed * Dt;
            int bin = (int)(x / Bin);
            if (bin < reach.Length) reach[bin] = Mathf.Max(reach[bin], y);
        }
    }
}
