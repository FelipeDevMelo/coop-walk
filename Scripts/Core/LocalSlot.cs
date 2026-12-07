namespace CoopWalk.Core;

/// <summary>
/// One local player on this machine: their controls and their camera/HUD.
/// <see cref="Id"/> is the controller id stored in the roster: the peer id online, or 1 to 4 in
/// local split-screen.
/// </summary>
public sealed class LocalSlot
{
    public long Id;
    public PlayerInput Controls;
    /// <summary>Split-screen only: the device behind <see cref="Controls"/>.</summary>
    public InputDevice Device;
    public CameraRig Rig;
}
