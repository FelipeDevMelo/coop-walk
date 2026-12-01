namespace CoopWalk.Levels.Elements;

/// <summary>Something that can open a door: a pressure plate, a pollinated flower, ...</summary>
public interface ITrigger
{
    bool IsActive { get; }
}
