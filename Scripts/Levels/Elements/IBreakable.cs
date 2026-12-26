using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// Something that breaks when a thrown thing hits it (an object, or the Small fairy). The host checks the
/// hits in <see cref="StrengthSystem"/>, so a new breakable needs no change there.
/// </summary>
public interface IBreakable
{
    bool Broken { get; set; }

    /// <summary>The stone that breaks it goes back to its place: where it falls it would be lost, or in the way.</summary>
    bool ReturnsStone { get; }

    /// <summary>Whether a projectile of the given radius centred at <paramref name="point"/> touches it.</summary>
    bool IsHitBy(Vector3 point, float radius);
}
