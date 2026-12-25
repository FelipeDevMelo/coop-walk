namespace CoopWalk.Levels.Elements;

/// <summary>
/// Something the group does once and for good, which <see cref="Progress"/> saves and brings back. It needs
/// a fixed node name: the saved game finds it by its path in the level.
/// </summary>
public interface IKept
{
    /// <summary>
    /// 0 while there is nothing to keep, otherwise how far it got. The host sets it when it loads a saved
    /// game, before anyone joins; from there it replicates like the real thing.
    /// </summary>
    int Kept { get; set; }
}
