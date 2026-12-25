using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// What counts as ground to take off from. A friend's head does while she stands on something herself or
/// holds on to a wall or a rope; one in the air does not. Otherwise two flyers could carry each other up
/// past any ledge, and Jaru's clinging would open nothing.
/// </summary>
public static class Footing
{
    private const float Below = 0.3f;

    /// <summary>Whether the fairy may jump and rest where she stands.</summary>
    public static bool Firm(FairyCharacter fairy) => fairy.IsOnFloor() && Held(fairy, 0);

    private static bool Held(FairyCharacter fairy, int depth)
    {
        if (fairy.Clinging || fairy.Hanging) return true;
        using var hit = new KinematicCollision3D();
        // Her whole foot, not a ray: she may stand at the very edge. Works for remote fairies too
        if (!fairy.TestMove(fairy.GlobalTransform, Vector3.Down * Below, hit)) return depth == 0;
        return hit.GetCollider() is not FairyCharacter friend || depth < FairyCatalog.Count && Held(friend, depth + 1);
    }
}
