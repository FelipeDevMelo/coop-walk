using Godot;
using System.Collections.Generic;

namespace CoopWalk.Magic;

/// <summary>
/// Host-side simulation of the channeled flower magics. Each fairy replicates her own magic
/// input (on/off and aim point); the host applies the effects here and the affected objects
/// replicate their state. Heavy's strength lives in <see cref="CarrySystem"/>.
///
/// To add a new magic: give the fairy's input in <see cref="FairyCharacter"/>, simulate it here,
/// add its target element under Levels/Elements, and register the target in <see cref="SetTargets"/>.
/// </summary>
public partial class MagicSystem : Node
{
    private const float SwarmRange = 15f;
    private const float PlantAimRadius = 2.5f;
    private const float PlantCastRange = 15f;
    /// <summary>Also the range of her visible light, so players see exactly what it can reveal.</summary>
    public const float LanternRevealRadius = 10f;

    public Game Game { get; set; }

    private Swarm _swarm;
    private readonly List<GrowPlant> _plants = new();
    private readonly List<HiddenPlatform> _hidden = new();

    public override void _Ready()
    {
        // Small's swarm exists for the whole session; it rests out of sight until used
        _swarm = new Swarm { Name = "Swarm", Position = new Vector3(0, -50, 0) };
        AddChild(_swarm);
    }

    /// <summary>Called by the level manager when a level loads.</summary>
    public void SetTargets(IEnumerable<GrowPlant> plants, IEnumerable<HiddenPlatform> hidden)
    {
        _plants.Clear();
        _plants.AddRange(plants);
        _hidden.Clear();
        _hidden.AddRange(hidden);
    }

    /// <summary>Host: applies each fairy's replicated magic state to the world.</summary>
    public void Simulate(float dt)
    {
        // Small: the swarm flies to her aim point (limited range), or rests with her
        var small = Game.Roster[FairyType.Small];
        var home = small.GlobalPosition + Vector3.Up * small.BodyHeight;
        var aim = small.MagicAim;
        if (home.DistanceTo(aim) > SwarmRange) aim = home + (aim - home).Normalized() * SwarmRange;
        _swarm.Steer(small.MagicActive ? aim : home, small.MagicActive, dt);

        // Swift: grows the seed she is aiming at, if it is within range
        var swift = Game.Roster[FairyType.Swift];
        if (swift.MagicActive)
        {
            foreach (var plant in _plants)
            {
                bool aimed = new Vector2(swift.MagicAim.X - plant.GlobalPosition.X, swift.MagicAim.Z - plant.GlobalPosition.Z).Length() < PlantAimRadius;
                bool inRange = swift.GlobalPosition.DistanceTo(plant.GlobalPosition) < PlantCastRange;
                if (aimed && inRange) plant.Grow(dt);
            }
        }

        // Lantern: her light reveals hidden platforms around her
        var lantern = Game.Roster[FairyType.Lantern];
        foreach (var platform in _hidden)
        {
            var from = lantern.GlobalPosition;
            platform.SetLit(lantern.MagicActive && from.DistanceTo(platform.ClosestPointTo(from)) < LanternRevealRadius, dt);
        }
    }

    /// <summary>What the fairy's magic button does, for the HUD.</summary>
    public string HintFor(FairyCharacter fairy) => fairy.Fairy switch
    {
        FairyType.Small => "Hold LMB / RT: send your animal swarm where you aim",
        FairyType.Swift => "Aim at a seed and hold LMB / RT: make it grow",
        FairyType.Lantern => "Hold LMB / RT: shine and reveal hidden paths",
        _ => "",
    };
}
