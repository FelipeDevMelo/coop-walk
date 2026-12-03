using Godot;

namespace CoopWalk.Bots;

/// <summary>
/// "Follow" behavior of a bot fairy, run by the host. Walks along a path on the level's navigation map
/// (<see cref="BotNavigation"/>) toward the leader, so bots go around walls; with no map or no route it
/// steers in a straight line. Stops when close enough, hops low obstacles, and catches up behind the
/// leader after being stuck for a while or falling far behind. Bots never walk off a ledge: at a
/// precipice they stop and wait for a way across.
/// One instance per fairy (it keeps the path and the stuck timer).
/// </summary>
public sealed class BotFollower
{
    private const float StopDistance = 2.2f;
    private const float StuckTeleportSeconds = 2.5f;
    private const float CatchUpDistance = 30f;

    private const float RepathSeconds = 0.3f;
    private const float WaypointReach = 0.7f;
    // A route that ends further than this from the leader is only partial: ignore it
    private const float RouteEndTolerance = 3f;
    // A bot steps down at most this far; anything deeper counts as a precipice
    private const float MaxDrop = 4f;
    // Higher than a bot's hop, so a step or wall ahead still counts as ground
    private const float ProbeHeight = 2f;

    private float _stuckTime;
    private float _repathTimer;
    private Vector3[] _path = System.Array.Empty<Vector3>();
    private int _pathIndex;

    /// <summary>Direction to walk this frame (zero when close enough), and whether to jump.</summary>
    public Vector3 Steer(FairyCharacter self, FairyCharacter leader, BotNavigation nav, float dt, out bool jump)
    {
        jump = false;
        if (leader == null)
        {
            _path = System.Array.Empty<Vector3>();
            return Vector3.Zero;
        }

        var to = leader.GlobalPosition - self.GlobalPosition;
        to.Y = 0;
        // Keep a little more room when carrying, so the object fits between carriers
        float stop = StopDistance + (self.Carrying != null ? self.Carrying.Size : 0f);
        if (to.Length() <= stop) return Vector3.Zero;

        var heading = to;
        if (nav != null)
        {
            _repathTimer -= dt;
            if (_repathTimer <= 0)
            {
                _repathTimer = RepathSeconds;
                RefreshPath(self, leader, nav);
            }
            heading = NextWaypointDirection(self) ?? to;
        }

        var dir = heading.Normalized();
        var ahead = self.GlobalPosition + dir * (self.Radius * 0.5f + 0.3f);
        if (!HasGround(self, ahead)) return Vector3.Zero;

        jump = self.IsOnFloor() && self.IsOnWall();
        return dir;
    }

    /// <summary>Whether there is something to stand on at, or not too far below, a point.</summary>
    private static bool HasGround(FairyCharacter self, Vector3 point)
    {
        var query = PhysicsRayQueryParameters3D.Create(
            point + Vector3.Up * ProbeHeight, point + Vector3.Down * MaxDrop);
        query.Exclude = new Godot.Collections.Array<Rid> { self.GetRid() };
        query.HitFromInside = true;
        return self.GetWorld3D().DirectSpaceState.IntersectRay(query).Count > 0;
    }

    private void RefreshPath(FairyCharacter self, FairyCharacter leader, BotNavigation nav)
    {
        var path = nav.FindPath(self.GlobalPosition, leader.GlobalPosition);
        bool complete = path.Length >= 2 && path[^1].DistanceTo(leader.GlobalPosition) <= RouteEndTolerance;
        _path = complete ? path : System.Array.Empty<Vector3>();
        _pathIndex = 1; // [0] is where we stand now
    }

    /// <summary>Horizontal direction to the next waypoint, or null when there is no usable route.</summary>
    private Vector3? NextWaypointDirection(FairyCharacter self)
    {
        while (_pathIndex < _path.Length)
        {
            var d = _path[_pathIndex] - self.GlobalPosition;
            d.Y = 0;
            if (d.Length() > WaypointReach) return d;
            _pathIndex++;
        }
        return null;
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
            // Behind the leader if there is floor there, else where the leader is. A leader flying
            // over a pit has neither: wait until they land
            var spot = leader.GlobalPosition - leader.Forward * 1.5f;
            if (!HasGround(self, spot)) spot = leader.GlobalPosition;
            if (!HasGround(self, spot)) return;
            self.GlobalPosition = spot + Vector3.Up * 0.5f;
            self.Velocity = Vector3.Zero;
            _stuckTime = 0;
            GD.Print($"{self.Stats.DisplayName} caught up with {leader.Stats.DisplayName}");
        }
    }
}
