using Godot;

namespace CoopWalk.Camera;

/// <summary>
/// Finds room for the camera above and behind a fairy: up from her head, then back, stopping short of
/// whatever is solid on the way. Godot's SpringArm3D is not enough in closed rooms: it leaves out the
/// way up, works a frame late when the view turns, and ignores a wall it already touches at the start.
/// </summary>
public sealed class CameraBoom
{
    private const float Clearance = 0.25f; // kept from walls, so the picture never cuts them open
    private const float CloseRise = 2f;    // full height from half the distance on
    private const float LookingDown = 0.3f; // how steep the view is when it comes down all the way
    private const float HeadRoom = 1.15f;  // kept from her head while there is room, in heights of the rise

    private readonly SphereShape3D _ball = new() { Radius = Clearance };
    private readonly PhysicsRayQueryParameters3D _ray = new();
    private readonly PhysicsShapeQueryParameters3D _sweep = new();

    public CameraBoom() => _sweep.Shape = _ball;

    /// <summary>What the camera passes through: the fairy it follows.</summary>
    public void Ignore(FairyCharacter fairy)
    {
        var bodies = new Godot.Collections.Array<Rid>();
        if (fairy != null) bodies.Add(fairy.GetRid());
        _ray.Exclude = bodies;
        _sweep.Exclude = bodies;
    }

    /// <summary>Where the camera goes, with <paramref name="up"/> and <paramref name="back"/> as wished from the head.</summary>
    public Vector3 Place(PhysicsDirectSpaceState3D space, Vector3 head, Vector3 up, Vector3 back)
    {
        float rise = Reach(space, head, up);
        // Also straight back from the head: what is lower than the camera must not hide the fairy
        float away = Mathf.Min(Reach(space, head + up * rise, back), Reach(space, head, back));
        // Close behind her it comes down too, or she would be under the edge of the picture; not into her, though
        float near = back.Length() * away / Mathf.Max(0.001f, up.Length());
        float over = Mathf.Sqrt(Mathf.Max(0, HeadRoom * HeadRoom - near * near));
        // Looking up it is the ground that is near, and the full height keeps the crosshair over her friends
        float down = Mathf.Clamp(back.Normalized().Y / LookingDown, 0, 1);
        var eye = head + up * Mathf.Min(rise, Mathf.Lerp(1, Mathf.Max(over, away * CloseRise), down)) + back * away;
        // In a doorway both ways can be free with the wall over it in between
        return head + (eye - head) * Reach(space, head, eye - head);
    }

    /// <summary>How much of the way is free, 0 to 1.</summary>
    private float Reach(PhysicsDirectSpaceState3D space, Vector3 from, Vector3 way)
    {
        float full = way.Length(), length = full;
        if (full < 0.001f) return 0;
        var direction = way / full;

        // The line comes first: unlike the ball, it also sees a wall that is touched from the start
        _ray.From = from;
        _ray.To = from + direction * (length + Clearance);
        using (var hit = space.IntersectRay(_ray))
        {
            if (hit.Count > 0)
            {
                // Seen at a slant, the same distance from the wall is farther along the way
                float facing = Mathf.Max(0.2f, Mathf.Abs(direction.Dot(hit["normal"].AsVector3())));
                length = Mathf.Clamp(from.DistanceTo(hit["position"].AsVector3()) - Clearance / facing, 0, length);
            }
        }

        // Then the ball, for corners the line passes by
        _sweep.Transform = new Transform3D(Basis.Identity, from);
        _sweep.Motion = direction * length;
        return length / full * space.CastMotion(_sweep)[0];
    }
}
