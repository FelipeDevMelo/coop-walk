using Godot;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// The optional loops off the trail: each leaves it, passes something worth finding and comes back to it
/// farther on. None is needed to reach the sprout, and none skips a puzzle of the trail.
/// - <see cref="Spring"/>: a green grove in the valley, for when Jaru can cling;
/// - <see cref="PaintedCave"/>: down a ledge in the canyon's near wall; its painting says which jar is right;
/// - <see cref="Lajedo"/>: on the plateau, jars on tall rocks;
/// - <see cref="FallenCactus"/>: a hollow trunk across the palisade, opened from the far side.
/// The footpath to the <see cref="OldMandacaru"/> is drawn here too, though the trail does need that one.
/// </summary>
public static class Detours
{
    /// <summary>The footpaths, drawn on the ground.</summary>
    private static readonly Vector2[][] Paths =
    {
        new Vector2[] { new(-17, -58), new(-4, -53.5f), new(18, -53), new(36, -58), new(46, -67.5f) },
        new Vector2[] { new(46, -78), new(43, -87), new(30, -93), new(14, -95), new(6, -96) },
        new Vector2[] { new(46, -67.5f), new(46, -78) },
        new Vector2[] { new(1, -95), new(-7, -96.5f), new(-15, -98.6f) },
        new Vector2[] { new(-77, -98.6f), new(-74, -91), new(-58, -85), new(-42, -83.5f), new(-22, -87), new(-3, -87) },
        new Vector2[] { new(17, -121.5f), new(0, -124), new(-20, -125.5f), new(-34, -127) },
        new Vector2[] { new(8, -163), new(20, -167), new(36, -167.5f), new(52, -172) },
        new Vector2[] { new(55, -182), new(54.5f, -191), new(43, -195), new(28, -195), new(12, -190), new(-4, -185) },
        new Vector2[] { new(-22, -222), new(-38, -229), new(-56, -231), new(-64, -227), new(-64, -183), new(-60, -174), new(-34, -171), new(-10, -176), new(0, -178) },
    };

    /// <summary>How far a spot is from the nearest detour.</summary>
    public static float Distance(float x, float z)
    {
        var at = new Vector2(x, z);
        float best = 1000;
        foreach (var path in Paths)
            for (int i = 0; i + 1 < path.Length; i++)
                best = Mathf.Min(best, at.DistanceTo(Geometry2D.GetClosestPointToSegment(at, path[i], path[i + 1])));
        return best;
    }

    /// <summary>Whether the dressing must leave a spot free.</summary>
    public static bool Occupies(float x, float z) =>
        Distance(x, z) < 3.2f || PaintedCave.Occupies(x, z) || FallenCactus.Away(x, z) < 14 || Spring.Occupies(x, z) || OldMandacaru.Occupies(x, z) || new Vector2(x, z).DistanceTo(Lajedo.Center) < 22;
}
