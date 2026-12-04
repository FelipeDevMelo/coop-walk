namespace CoopWalk.Levels.Elements;

/// <summary>
/// A level object whose state only the host decides. The level manager sets <see cref="Simulate"/>
/// on every such object when a level loads, so a new element type needs no change there.
/// </summary>
public interface IHostSimulated
{
    bool Simulate { get; set; }
}
