namespace CoopWalk.Core;

/// <summary>
/// One local player on this machine: their controls and their camera/HUD.
/// <see cref="Id"/> is the player id stored in the roster (see <see cref="PlayerId"/>), or 0 before
/// a session starts.
/// </summary>
public sealed class LocalSlot
{
    public long Id;
    /// <summary>0 for this machine's first player, 1 to 3 for friends sharing the screen. Never changes.</summary>
    public int Seat;
    public PlayerInput Controls;
    /// <summary>The device behind <see cref="Controls"/>. Meaningless for a player alone, who uses them all.</summary>
    public InputDevice Device;
    public CameraRig Rig;
}
