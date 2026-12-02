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
    private const float DrainPerSecond = 1f;
    private const float RechargePerSecond = 2f;
    private const float Acceleration = 30f;

    private float _coyote;
    private float _buffer;
    private bool _releasedInAir;
    private float _takeoffY;

    /// <summary>Returns the new vertical velocity and updates the fairy's energy.</summary>
    public float Step(in FairyStats stats, bool onFloor, float y, float velocityY,
        bool jumpHeld, bool jumpPressed, bool canJump, bool canRecharge, ref float energy, float dt)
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
            return stats.JumpVelocity;
        }
        if (onFloor) return 0;

        // Press jump again in the air and hold it to fly while energy lasts.
        // Above the fairy's max flight height (measured from takeoff) she only hovers.
        if (canJump && jumpHeld && _releasedInAir && energy > 0)
        {
            float targetRise = y - _takeoffY < stats.MaxFlyHeight ? stats.FlyRiseSpeed : 0f;
            energy = Mathf.Max(0, energy - DrainPerSecond * dt);
            return Mathf.MoveToward(velocityY, targetRise, Acceleration * dt);
        }
        return velocityY - Gravity * dt;
    }
}
