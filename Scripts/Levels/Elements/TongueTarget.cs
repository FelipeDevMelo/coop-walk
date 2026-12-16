using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// Something the frog's tongue can catch and pull while Small rides it (a broken bridge, a gourd).
/// <see cref="MagicSystem"/> picks the one she aims at and steps every target on the host.
/// </summary>
public abstract partial class TongueTarget : Node3D
{
    /// <summary>Where the tongue sticks, in world space.</summary>
    public abstract Vector3 GrabPoint { get; }

    /// <summary>Host only, every physics frame: whether the tongue is pulling it now.</summary>
    public abstract void Step(bool pulled, float dt);
}
