using Godot;

namespace CoopWalk.Bots;

/// <summary>
/// "Follow" behavior of a bot fairy, run by the host. Straight-line steering toward the leader
/// (no pathfinding yet): walk until close enough, hop when blocked by a wall, and catch up behind
/// the leader after being stuck for a while or falling far behind.
/// One instance per fairy (it keeps the stuck timer).
/// </summary>
public sealed class BotFollower
{
    private const float StopDistance = 2.2f;
    private const float StuckTeleportSeconds = 2.5f;
    private const float CatchUpDistance = 30f;

    private float _stuckTime;

    /// <summary>Direction to walk this frame (zero when close enough), and whether to jump.</summary>
    public Vector3 Steer(FairyCharacter self, FairyCharacter leader, out bool jump)
    {
        jump = false;
        if (leader == null) return Vector3.Zero;

        var to = leader.GlobalPosition - self.GlobalPosition;
        to.Y = 0;
        // Keep a little more room when carrying, so the object fits between carriers
        float stop = StopDistance + (self.Carrying != null ? self.Carrying.Size : 0f);
        if (to.Length() <= stop) return Vector3.Zero;

        jump = self.IsOnFloor() && self.IsOnWall();
        return to.Normalized();
    }

    /// <summary>Call after moving. Teleports behind the leader when stuck or too far behind.</summary>
    public void Unstick(FairyCharacter self, FairyCharacter leader, Vector3 dir, float dt)
    {
        // Never teleport while carrying: the object would be left behind
        if (leader == null || self.Carrying != null) { _stuckTime = 0; return; }

        float distance = self.GlobalPosition.DistanceTo(leader.GlobalPosition);
        var real = self.GetRealVelocity();
        bool trying = dir != Vector3.Zero;
        bool barelyMoving = new Vector2(real.X, real.Z).Length() < 0.5f;
        _stuckTime = trying && barelyMoving ? _stuckTime + dt : 0;

        if (_stuckTime > StuckTeleportSeconds || distance > CatchUpDistance)
        {
            self.GlobalPosition = leader.GlobalPosition - leader.Forward * 1.5f + Vector3.Up * 0.5f;
            self.Velocity = Vector3.Zero;
            _stuckTime = 0;
            GD.Print($"{self.Stats.DisplayName} caught up with {leader.Stats.DisplayName}");
        }
    }
}
