using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Magic;

/// <summary>
/// The flower magic's effect on the world. Each fairy replicates her own magic input (on/off, aim
/// point, mount); the host applies the effects here and the affected objects replicate their state.
/// Things every peer can work out alone (clues, the mount model) are updated on every peer.
/// Heavy's abilities live in <see cref="CarrySystem"/> and <see cref="StrengthSystem"/>.
///
/// To add a new magic: give the fairy's input in <see cref="FairyCharacter"/>, simulate it here,
/// add its target element under Levels/Elements, and collect it in <see cref="SetTargets"/>.
/// </summary>
public partial class MagicSystem : Node
{
    private const float PlantAimRadius = 2.5f;
    private const float PlantCastRange = 15f;
    /// <summary>Also the range of her visible light, so players see exactly what it can reveal.</summary>
    public const float LanternRevealRadius = 10f;
    private const float WakeRadius = 7f;
    private const float TongueRange = 30f;
    private const float TongueAimDegrees = 22f;

    public Game Game { get; set; }

    private readonly List<GrowPlant> _plants = new();
    private readonly List<GrowBranch> _branches = new();
    private readonly List<HiddenPlatform> _hidden = new();
    private readonly List<LightClue> _clues = new();
    private readonly List<LightChest> _chests = new();
    private readonly List<LightMoth> _moths = new();
    private readonly List<AnimalMount> _mounts = new();
    private readonly List<TongueTarget> _tongueTargets = new();
    private TongueTarget _tongue; // what the frog's tongue holds now (worked out on every peer)

    /// <summary>Called by the level manager when a level loads (same order on every peer).</summary>
    public void SetTargets(IReadOnlyList<Node> nodes)
    {
        Collect(_plants, nodes);
        Collect(_branches, nodes);
        Collect(_hidden, nodes);
        Collect(_clues, nodes);
        Collect(_chests, nodes);
        Collect(_moths, nodes);
        Collect(_mounts, nodes);
        Collect(_tongueTargets, nodes);
        _tongue = null;
    }

    private static void Collect<T>(List<T> into, IReadOnlyList<Node> nodes)
    {
        into.Clear();
        into.AddRange(nodes.OfType<T>());
    }

    /// <summary>Host: applies each fairy's replicated magic state to the world.</summary>
    public void Simulate(float dt)
    {
        // Swift: seeds and branches last only while she holds her magic on them
        var swift = Game.Roster[FairyType.Swift];
        foreach (var plant in _plants)
        {
            bool aimed = new Vector2(swift.MagicAim.X - plant.GlobalPosition.X, swift.MagicAim.Z - plant.GlobalPosition.Z).Length() < PlantAimRadius;
            // The flower lifts a friend, never Ipe herself
            bool onIt = new Vector2(swift.GlobalPosition.X - plant.GlobalPosition.X, swift.GlobalPosition.Z - plant.GlobalPosition.Z).Length() < 1.2f &&
                        swift.GlobalPosition.Y > plant.GlobalPosition.Y + 0.3f;
            aimed &= !onIt;
            if (swift.MagicActive && aimed && swift.GlobalPosition.DistanceTo(plant.GlobalPosition) < PlantCastRange) plant.Grow(dt);
            else plant.Wither(dt);
        }
        foreach (var branch in _branches)
        {
            bool held = swift.MagicActive && branch.IsAimedAt(swift.MagicAim) &&
                        swift.GlobalPosition.DistanceTo(branch.GlobalPosition) < PlantCastRange;
            branch.Step(held, dt);
        }

        // Lantern: her light reveals platforms and chests, and draws the moths
        var lantern = Game.Roster[FairyType.Lantern];
        var from = lantern.GlobalPosition;
        foreach (var platform in _hidden)
            platform.SetLit(lantern.MagicActive && from.DistanceTo(platform.ClosestPointTo(from)) < LanternRevealRadius, dt);
        foreach (var chest in _chests)
            if (lantern.MagicActive && from.DistanceTo(chest.GlobalPosition) < LanternRevealRadius) chest.Found = true;
        var heart = from + Vector3.Up * lantern.BodyHeight * 0.6f;
        foreach (var moth in _moths)
            if (moth.Hunt(heart, lantern.MagicActive, dt)) Rpc(nameof(SetCaught), (int)FairyType.Lantern);
        foreach (var mount in _mounts)
            if (mount.Asleep && lantern.MagicActive && from.DistanceTo(mount.GlobalPosition) < WakeRadius) mount.Asleep = false;

        // Small: the frog's tongue pulls what it caught
        foreach (var target in _tongueTargets) target.Step(target == _tongue, dt);
    }

    /// <summary>Every peer: keeps hold of the caught target, or catches the one she aims at.</summary>
    private void UpdateTongue(FairyCharacter small)
    {
        var mouth = small.GlobalPosition + Vector3.Up * 0.8f;
        if (!small.MagicActive || small.Riding < 0) _tongue = null;
        else if (_tongue == null || mouth.DistanceTo(_tongue.GrabPoint) > TongueRange + 2f)
        {
            var look = small.MagicAim - mouth;
            _tongue = null;
            float best = TongueAimDegrees;
            foreach (var target in _tongueTargets)
            {
                var to = target.GrabPoint - mouth;
                float angle = Mathf.RadToDeg(look.AngleTo(to));
                if (to.Length() > TongueRange || angle >= best) continue;
                best = angle;
                _tongue = target;
            }
            if (_tongue != null) GD.Print($"The frog's tongue catches {_tongue.Name}");
        }
    }

    public override void _Process(double delta)
    {
        if (Game.Levels.Current == null) return;

        var lantern = Game.Roster[FairyType.Lantern];
        foreach (var clue in _clues)
            clue.SetLit(lantern.MagicActive && lantern.GlobalPosition.DistanceTo(clue.GlobalPosition) < LanternRevealRadius);

        var small = Game.Roster[FairyType.Small];
        UpdateTongue(small);
        for (int i = 0; i < _mounts.Count; i++)
        {
            _mounts[i].Follow(small.Riding == i ? small : null);
            _mounts[i].ShowTongue(small.Riding == i && _tongue != null ? _tongue.GrabPoint : null);
        }
    }

    /// <summary>A hazard caught a fairy: only the peer simulating her moves her back.</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SetCaught(int index)
    {
        var fairy = Game.Roster.Get(index);
        GD.Print($"{fairy.Stats.DisplayName} was caught");
        if (fairy.IsMultiplayerAuthority()) fairy.Respawn();
    }

    /// <summary>What the fairy's magic button does, for the HUD.</summary>
    public string HintFor(FairyCharacter fairy) => fairy.Fairy switch
    {
        FairyType.Small when fairy.Riding >= 0 => Loc.T("{0}: leap   |   Hold {1}: tongue   |   {2}: get off", Bindings.Hint(InputSetup.Jump), Bindings.Hint(InputSetup.Throw), Bindings.Hint(InputSetup.Magic)),
        FairyType.Small when FairyMagic.MountInReach(fairy) >= 0 => Loc.T("{0}: talk to the animal and ride it", Bindings.Hint(InputSetup.Magic)),
        FairyType.Small => FairyMagic.SleeperInReach(fairy) ? Loc.T("The frog is fast asleep in the dark") : Loc.T("Find an animal to talk to"),
        FairyType.Swift => Loc.T("Hold {0} on a seed or golden mark   |   {1} in the air: dash", Bindings.Hint(InputSetup.Magic), Bindings.Hint(InputSetup.Throw)),
        FairyType.Lantern => Loc.T("Hold {0}: shine and reveal hidden things", Bindings.Hint(InputSetup.Magic)),
        _ => "",
    };
}
