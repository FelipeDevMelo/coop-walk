using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// A fairy's vertical movement: ground jump (with coyote time and jump buffering), limited flight
/// and the energy recharge on the ground. Runs only where the fairy is simulated.
/// </summary>
public sealed class FairyFlight
{
    /// <summary>A jump still works this long after walking off a ledge.</summary>
    public const float CoyoteSeconds = 0.12f;
    /// <summary>A press this long before landing jumps on touchdown.</summary>
    public const float BufferSeconds = 0.15f;

    private const float Gravity = 20f;

    // The jump arc. Near the top gravity eases (a moment of float), the way down is a little heavier,
    // and letting go of the button early cuts the rise. None of it changes how high a full jump goes:
    // <see cref="LaunchSpeed"/> is worked out so the arc still peaks exactly at JumpVelocity^2 / (2 g).
    private const float ApexFraction = 0.25f;  // the "top" is the last quarter of the launch speed, up and down
    private const float ApexGravity = 0.7f;    // gravity there, as a share of normal
    private const float FallGravity = 1.3f;    // gravity on the way down, as a share of normal
    private const float CutGravity = 2.5f;     // gravity while a rising jump is cut short
    private const float MinHoldSeconds = 0.06f; // a tap still hops: release is ignored this long after takeoff
    private const float DrainPerSecond = 1f;
    private const float RechargePerSecond = 2f;
    private const float Acceleration = 30f;

    private float _coyote;
    private float _buffer;
    private bool _releasedInAir;
    private float _takeoffY;
    private float _arcTime;
    private bool _inArc;

    /// <summary>
    /// The speed a jump leaves the ground at. A little under JumpVelocity, because the float at the top
    /// adds height; the two cancel, so a full jump peaks where it always did.
    /// </summary>
    public static float LaunchSpeed(in FairyStats stats)
    {
        float top = stats.JumpVelocity * ApexFraction;
        return Mathf.Sqrt(stats.JumpVelocity * stats.JumpVelocity - top * top * (1f / ApexGravity - 1f));
    }

    /// <summary>
    /// Returns the new vertical velocity and updates the fairy's energy. <paramref name="variableJump"/>:
    /// letting go early cuts the jump (players; bots tap once and always jump in full).
    /// </summary>
    public float Step(in FairyStats stats, bool onFloor, float y, float velocityY,
        bool jumpHeld, bool jumpPressed, bool canJump, bool canRecharge, ref float energy, float dt,
        bool variableJump = true)
    {
        _coyote = onFloor ? CoyoteSeconds : _coyote - dt;
        _buffer = jumpPressed ? BufferSeconds : _buffer - dt;
        if (!canJump) _buffer = 0;

        if (onFloor)
        {
            if (canRecharge) energy = Mathf.Min(stats.MaxEnergy, energy + RechargePerSecond * dt);
            _releasedInAir = false;
            _takeoffY = y;
        }
        else if (!jumpHeld) _releasedInAir = true;

        if (_buffer > 0 && _coyote > 0)
        {
            // Both windows are spent, so one press can never jump twice
            _buffer = _coyote = 0;
            _releasedInAir = false;
            _takeoffY = y;
            _inArc = true;
            _arcTime = 0;
            return LaunchSpeed(stats);
        }
        if (onFloor)
        {
            _inArc = false;
            return 0;
        }

        // Press jump again in the air and hold it to fly while energy lasts.
        // Above the fairy's max flight height (measured from takeoff) she only hovers.
        if (canJump && jumpHeld && _releasedInAir && energy > 0)
        {
            _inArc = false; // flying: the arc's gravity no longer applies
            float targetRise = y - _takeoffY < stats.MaxFlyHeight ? stats.FlyRiseSpeed : 0f;
            energy = Mathf.Max(0, energy - DrainPerSecond * dt);
            return Mathf.MoveToward(velocityY, targetRise, Acceleration * dt);
        }
        float gravity = Gravity;
        if (_inArc)
        {
            _arcTime += dt;
            float top = stats.JumpVelocity * ApexFraction;
            if (Mathf.Abs(velocityY) < top) gravity *= ApexGravity;
            else if (velocityY < 0) gravity *= FallGravity;
            else if (variableJump && !jumpHeld && _arcTime > MinHoldSeconds) gravity *= CutGravity;
        }
        return velocityY - gravity * dt;
    }
}
