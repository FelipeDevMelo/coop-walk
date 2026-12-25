using Godot;
using System.Linq;

namespace CoopWalk.Fairies;

/// <summary>
/// States that replace a fairy's normal movement: the Heavy fairy clinging to a marked wall or
/// hanging on a rope, and the Small fairy being held or flying after a throw. Runs only where the
/// fairy is simulated; the resulting flags replicate, so a parked bot keeps clinging or hanging.
/// </summary>
public sealed class FairySpecialMoves
{
    private const float ClimbSpeed = 1.2f;
    private const float ClingReach = 0.45f; // beyond the body radius
    private const float RopeReach = 1.1f;
    private const float Gravity = 20f;
    private const float MinFlightSeconds = 0.15f;

    private const float DashSpeed = 22f;
    private const float DashSeconds = 0.2f;

    private float _flightTime;
    private float _dashTime;
    private bool _dashed;
    private Vector3 _wallNormal;

    /// <summary>Whether the rope's handle is close enough for this fairy to take.</summary>
    public static bool CanReach(FairyCharacter f, PullRope rope)
    {
        var d = rope.GlobalPosition - f.GlobalPosition;
        return new Vector2(d.X, d.Z).Length() < RopeReach && rope.HandleY - f.GlobalPosition.Y < f.BodyHeight + 1.8f;
    }

    public static PullRope RopeInReach(FairyCharacter f) =>
        f.GetTree().GetNodesInGroup(PullRope.Group).OfType<PullRope>().FirstOrDefault(r => CanReach(f, r));

    public static bool FacesClingSurface(FairyCharacter f) => WallAt(f, f.GlobalPosition, f.Forward, out _);

    /// <summary>A spiny wall ahead, but her own spines are still too short for it.</summary>
    public static bool FacesSlipperyWall(FairyCharacter f) => SurfaceAt(f, f.GlobalPosition, f.Forward, out _) is { Slippery: true };

    /// <summary>Moves the fairy if she is in a special state; false means normal movement applies.</summary>
    public bool TakeOver(FairyCharacter f, bool local, float dt)
    {
        if (f.HeldBy is { } holder)
        {
            f.GlobalPosition = holder.GlobalPosition + Vector3.Up * (holder.BodyHeight + 0.1f);
            f.Velocity = Vector3.Zero;
            return true;
        }
        if (f.Launched) return Fly(f, dt);
        if (f.Fairy == FairyType.Swift) return Dash(f, local, dt);
        return f.Fairy == FairyType.Heavy && (Hang(f, local, dt) || Cling(f, local, dt));
    }

    /// <summary>Swift's air dash: once per time in the air, straight ahead and level.</summary>
    private bool Dash(FairyCharacter f, bool local, float dt)
    {
        if (f.IsOnFloor() && _dashTime <= 0) _dashed = false;
        if (local && !_dashed && !f.IsOnFloor() && !f.MagicActive && (f.Controls?.Consume(GameAction.Throw) ?? false))
        {
            var input = f.Controls.Move();
            var dir = input == Vector2.Zero
                ? f.Forward
                : new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, f.Rig?.Yaw ?? 0f).Normalized();
            f.FaceDirection(dir);
            _dashed = true;
            _dashTime = DashSeconds;
            GD.Print($"{f.Stats.DisplayName} dashes");
            f.Rig?.Kick(9f);
        }
        if (_dashTime <= 0) return false;
        _dashTime -= dt;
        f.Velocity = f.Forward * DashSpeed;
        f.MoveAndSlide();
        return true;
    }

    public void StartFlight() => _flightTime = 0;

    /// <summary>No air control: a ballistic arc until she lands.</summary>
    private bool Fly(FairyCharacter f, float dt)
    {
        _flightTime += dt;
        f.Velocity += Vector3.Down * Gravity * dt;
        f.MoveAndSlide();
        if (_flightTime > MinFlightSeconds && f.IsOnFloor()) f.Launched = false;
        return true;
    }

    // Players hold magic or grab to stay attached; a bot stays until she is told to follow
    private static bool Wants(FairyCharacter f, bool local) => local
        ? f.Controls != null && (f.Controls.Held(GameAction.Magic) || f.Controls.Held(GameAction.Grab))
        : f.FollowTarget == null || f.Intent.Hold;

    private static bool Hang(FairyCharacter f, bool local, float dt)
    {
        var rope = f.Carrying == null && (local || f.Hanging || f.Intent.Hang) && Wants(f, local) ? RopeInReach(f) : null;
        if (rope == null)
        {
            f.Hanging = false;
            return false;
        }
        if (!f.Hanging) GD.Print($"{f.Stats.DisplayName} hangs on {rope.Name}");
        f.Hanging = true;
        f.Velocity = Vector3.Zero;
        var at = rope.GlobalPosition;
        at.Y = Mathf.Max(rope.GlobalPosition.Y, rope.HandleY - f.BodyHeight);
        f.GlobalPosition = f.GlobalPosition.MoveToward(at, 8f * dt);
        return true;
    }

    private bool Cling(FairyCharacter f, bool local, float dt)
    {
        bool start = (local || f.Intent.Cling) && !f.Clinging;
        if (f.Carrying != null || !(start || f.Clinging) || !Wants(f, local))
        {
            f.Clinging = false;
            return false;
        }
        if (start)
        {
            if (!WallAt(f, f.GlobalPosition, f.Forward, out _wallNormal)) return false;
            f.Clinging = true;
            f.FaceDirection(-_wallNormal);
            GD.Print($"{f.Stats.DisplayName} clings to a wall");
        }

        f.Velocity = Vector3.Zero;
        if (!local && f.Intent.Creep == Vector2.Zero) return true; // a parked fairy stays put

        // Creep over the wall: forward/back climbs, left/right shifts along it, never off the marks
        var input = local ? f.Controls?.Move() ?? Vector2.Zero : f.Intent.Creep;
        var normal = f.GlobalBasis.Z; // she faces the wall, so her back points away from it
        var right = Vector3.Up.Cross(normal).Normalized();
        var velocity = (right * input.X + Vector3.Up * -input.Y) * ClimbSpeed;
        if (velocity != Vector3.Zero && WallAt(f, f.GlobalPosition + velocity * dt, -normal, out _))
        {
            f.Velocity = velocity;
            f.MoveAndSlide();
        }
        return true;
    }

    private static bool WallAt(FairyCharacter f, Vector3 position, Vector3 forward, out Vector3 normal) =>
        SurfaceAt(f, position, forward, out normal) is { Slippery: false };

    private static ClingSurface SurfaceAt(FairyCharacter f, Vector3 position, Vector3 forward, out Vector3 normal)
    {
        normal = Vector3.Zero;
        var from = position + Vector3.Up * (f.BodyHeight * 0.5f);
        // Freed at once, not left for the garbage collector: the HUD asks every frame
        using var query = PhysicsRayQueryParameters3D.Create(from, from + forward * (f.Radius + ClingReach));
        query.Exclude = new Godot.Collections.Array<Rid> { f.GetRid() };
        var hit = f.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0 || hit["collider"].AsGodotObject() is not ClingSurface surface) return null;
        normal = hit["normal"].AsVector3();
        return Mathf.Abs(normal.Y) < 0.3f ? surface : null;
    }
}
