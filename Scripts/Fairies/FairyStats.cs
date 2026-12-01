using Godot;

namespace CoopWalk.Fairies;

/// <summary>The four playable fairies. Each one pairs a body type with the magic of a Brazilian flower.</summary>
public enum FairyType
{
    Heavy,   // Cactus (mandacaru): strong, flies low and briefly
    Small,   // Orchid / bromeliad: tiny, fits through gaps, flies high and long
    Swift,   // Golden trumpet tree (ipe-amarelo): fast, long jumps
    Lantern, // Victoria water lily: glows and reveals hidden things
}

/// <summary>Physical stats of a fairy. Values are placeholders to be tuned in playtests.</summary>
public readonly record struct FairyStats(
    string DisplayName,
    string Flower,
    Color Color,
    float Scale,
    float Speed,
    float JumpVelocity,
    float MaxEnergy,
    float FlyRiseSpeed,
    float MaxFlyHeight,
    bool Glows,
    int Strength);

public static class FairyCatalog
{
    public const int Count = 4;

    public static FairyStats Get(FairyType type) => type switch
    {
        FairyType.Heavy => new FairyStats(
            "Heavy", "Cactus", new Color(0.35f, 0.6f, 0.3f),
            Scale: 1.3f, Speed: 5f, JumpVelocity: 6f,
            MaxEnergy: 1.5f, FlyRiseSpeed: 2.5f, MaxFlyHeight: 2f, Glows: false, Strength: 3),

        FairyType.Small => new FairyStats(
            "Small", "Orchid", new Color(0.8f, 0.45f, 0.85f),
            Scale: 0.6f, Speed: 6f, JumpVelocity: 7f,
            MaxEnergy: 5f, FlyRiseSpeed: 4f, MaxFlyHeight: 8f, Glows: false, Strength: 1),

        FairyType.Swift => new FairyStats(
            "Swift", "Golden trumpet", new Color(0.98f, 0.8f, 0.15f),
            Scale: 0.9f, Speed: 9f, JumpVelocity: 8.5f,
            MaxEnergy: 2.5f, FlyRiseSpeed: 3.5f, MaxFlyHeight: 4f, Glows: false, Strength: 1),

        _ => new FairyStats(
            "Lantern", "Water lily", new Color(0.95f, 0.85f, 0.9f),
            Scale: 1f, Speed: 6f, JumpVelocity: 7f,
            MaxEnergy: 3f, FlyRiseSpeed: 3.5f, MaxFlyHeight: 4f, Glows: true, Strength: 1),
    };
}
