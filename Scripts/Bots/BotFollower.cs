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
    /// <summary>How much further down she jumps from a place no route leads away from.</summary>
    private const float PerchDrop = 8f;
    // Higher than a bot's hop, so a step or wall ahead still counts as ground
    private const float ProbeHeight = 2f;

    private float _stuckTime;
    private float _repathTimer;
    private Vector3[] _path = System.Array.Empty<Vector3>();
    private int _pathIndex;
    private Vector3 _pathGoal;
    private float _airTime;
    private const float BlockedSeconds = 0.4f;
    private const float DetourSeconds = 0.8f;
    private float _blocked;
    private float _detour;
    private float _detourSide = 1f;

    // A flying bot takes off this close (horizontally) to a goal above her, then rises in place
    private const float TakeOffDistance = 2f;

    /// <summary>
    /// A bot's movement this frame: toward her mind's goal (flying up if allowed), else after her leader.
    /// Standing still, she turns toward what she is looking at.
    /// </summary>
    public Vector3 Drive(FairyCharacter self, BotIntent intent, BotNavigation nav, float dt, out bool jump, out bool hold)
    {
        hold = false;
        Vector3 dir;
        if (intent.Goal is not { } goal) dir = Steer(self, self.FollowTarget, nav, dt, out jump);
        else if (intent.MayFly) dir = FlyTo(self, goal, intent.StopDistance, intent.TakeOffHere, nav, dt, out jump, out hold);
        else dir = SteerTo(self, goal, intent.StopDistance, intent.Straight ? null : nav, dt, out jump, intent.MayDrop);

        if (dir == Vector3.Zero && intent.LookAt is { } at)
        {
            var d = at - self.GlobalPosition;
            if (new Vector2(d.X, d.Z).Length() > 0.2f)
                self.Rotation = new Vector3(0, Mathf.LerpAngle(self.Rotation.Y, Mathf.Atan2(-d.X, -d.Z), 6f * dt), 0);
        }
        return dir;
    }

    /// <summary>Direction to walk this frame toward the leader (zero when close enough), and whether to jump.</summary>
    public Vector3 Steer(FairyCharacter self, FairyCharacter leader, BotNavigation nav, float dt, out bool jump)
    {
        jump = false;
        if (leader == null)
        {
            _path = System.Array.Empty<Vector3>();
            return Vector3.Zero;
        }
        // Keep a little more room when carrying, so the object fits between carriers
        float stop = StopDistance + (self.Carrying != null ? self.Carrying.Size : 0f);
        return SteerTo(self, leader.GlobalPosition, stop, nav, dt, out jump);
    }

    /// <summary>Direction to walk toward a point (zero when within <paramref name="stop"/>), and whether to hop.</summary>
    public Vector3 SteerTo(FairyCharacter self, Vector3 goal, float stop, BotNavigation nav, float dt, out bool jump, bool mayDrop = false)
    {
        jump = false;
        var to = goal - self.GlobalPosition;
        to.Y = 0;
        if (to.Length() <= stop) return Vector3.Zero;

        var heading = to;
        if (nav != null)
        {
            _repathTimer -= dt;
            if (_repathTimer <= 0 || _pathGoal.DistanceTo(goal) > 1f)
            {
                _repathTimer = RepathSeconds;
                RefreshPath(self, goal, nav);
            }
            heading = NextWaypointDirection(self) ?? to;
        }

        var dir = Detour(self, heading.Normalized(), dt);
        Vector3 Ahead() => self.GlobalPosition + dir * (self.Radius * 0.5f + 0.3f);
        if (!mayDrop && !HasGround(self, Ahead()) && LastCorner(self) is { } back) dir = back;
        var ahead = Ahead();
        if (!mayDrop && !HasGround(self, ahead) && !(Stranded(self, nav) && HasGround(self, ahead + Vector3.Down * PerchDrop))) return Vector3.Zero;

        jump = self.IsOnFloor() && self.IsOnWall() && self.Carrying == null;
        return dir;
    }

    /// <summary>
    /// Things that are not on the map (jars, stones, other fairies) block her head-on: after a moment
    /// against one, walk along it for a while, always to the same side, until it is out of the way.
    /// </summary>
    private Vector3 Detour(FairyCharacter self, Vector3 dir, float dt)
    {
        var real = self.GetRealVelocity();
        bool blocked = self.IsOnWall() && new Vector2(real.X, real.Z).Length() < 1f &&
                       dir.Dot(self.GetWallNormal()) < -0.5f;
        _blocked = blocked ? _blocked + dt : 0;
        if (_blocked > BlockedSeconds) _detour = DetourSeconds;
        if (_detour <= 0) return dir;
        _detour -= dt;
        var side = Vector3.Up.Cross(dir).Normalized() * _detourSide;
        if (blocked && _blocked > BlockedSeconds * 4) _detourSide = -_detourSide; // a dead end: try the other side
        return (side * 0.9f + dir * 0.3f).Normalized();
    }

    /// <summary>
    /// Toward a point that may be above her: walk close, take off, rise in place until above it, then
    /// glide over. <paramref name="hold"/> is the jump button held (flight). <paramref name="takeOffHere"/>:
    /// she stands on a perch, so walking closer first would take her off it.
    /// </summary>
    public Vector3 FlyTo(FairyCharacter self, Vector3 goal, float stop, bool takeOffHere, BotNavigation nav, float dt, out bool jump, out bool hold)
    {
        hold = false;
        float rise = goal.Y - self.GlobalPosition.Y;
        var flat = goal - self.GlobalPosition;
        flat.Y = 0;
        bool grounded = self.IsOnFloor();
        // Flight starts with a second press in the air: let go of jump right after taking off
        _airTime = grounded ? 0 : _airTime + dt;
        if (grounded && rise < 0.4f) return SteerTo(self, goal, stop, nav, dt, out jump);
        if (grounded && !takeOffHere && flat.Length() > TakeOffDistance) return SteerTo(self, goal, TakeOffDistance * 0.8f, nav, dt, out jump);
        // Low on energy: catch her breath on the ground before taking off again
        if (grounded && self.Energy < self.Stats.MaxEnergy * 0.9f)
        {
            jump = false;
            return Vector3.Zero;
        }
        jump = grounded;
        // Over the spot: stop flying and drop onto it
        bool over = flat.Length() <= stop && rise < 0;
        hold = !grounded && _airTime > 0.12f && rise > -0.6f && !over;
        // Flight tops out about at the ledge: glide in as soon as her feet clear it
        return rise < -0.05f && flat.Length() > stop ? flat.Normalized() : Vector3.Zero;
    }

    /// <summary>On top of something that is not on the map (thrown up there, say): the only way on is down.</summary>
    private static bool Stranded(FairyCharacter self, BotNavigation nav) =>
        nav?.Nearest(self.GlobalPosition) is { } floor && self.IsOnFloor() && self.GlobalPosition.Y - floor.Y > 2;

    /// <summary>Whether there is something to stand on at, or not too far below, a point.</summary>
    public static bool HasGround(FairyCharacter self, Vector3 point)
    {
        using var query = PhysicsRayQueryParameters3D.Create(
            point + Vector3.Up * ProbeHeight, point + Vector3.Down * MaxDrop);
        query.Exclude = new Godot.Collections.Array<Rid> { self.GetRid() };
        query.HitFromInside = true;
        return self.GetWorld3D().DirectSpaceState.IntersectRay(query).Count > 0;
    }

    private void RefreshPath(FairyCharacter self, Vector3 goal, BotNavigation nav)
    {
        _pathGoal = goal;
        var path = nav.FindPath(self.GlobalPosition, goal);
        bool complete = path.Length >= 2 && path[^1].DistanceTo(goal) <= RouteEndTolerance;
        _path = complete ? path : System.Array.Empty<Vector3>();
        _pathIndex = 1; // [0] is where we stand now
    }

    /// <summary>
    /// Direction to the waypoint she took as reached from a little way off, or null when she is on it: at the
    /// start of a narrow crossing, cutting that corner would have her aim beside it.
    /// </summary>
    private Vector3? LastCorner(FairyCharacter self)
    {
        if (_pathIndex < 2 || _pathIndex > _path.Length) return null;
        var d = (_path[_pathIndex - 1] - self.GlobalPosition) with { Y = 0 };
        return d.Length() > 0.2f ? d.Normalized() : null;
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
            if (WallBetween(self, leader, spot) || !HasGround(self, spot)) spot = leader.GlobalPosition;
            if (!HasGround(self, spot)) return;
            self.GlobalPosition = spot + Vector3.Up * 0.5f;
            self.Velocity = Vector3.Zero;
            _stuckTime = 0;
            GD.Print($"{self.Stats.DisplayName} caught up with {leader.Stats.DisplayName}");
        }
    }

    /// <summary>A leader with her back to a wall: behind her is inside it.</summary>
    private static bool WallBetween(FairyCharacter self, FairyCharacter leader, Vector3 spot)
    {
        var chest = Vector3.Up * self.BodyHeight * 0.5f;
        var past = spot + (spot - leader.GlobalPosition).Normalized() * self.Radius;
        using var query = PhysicsRayQueryParameters3D.Create(leader.GlobalPosition + chest, past + chest);
        query.Exclude = new Godot.Collections.Array<Rid> { self.GetRid(), leader.GetRid() };
        return self.GetWorld3D().DirectSpaceState.IntersectRay(query).Count > 0;
    }
}
