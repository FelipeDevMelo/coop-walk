using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Bots;

/// <summary>
/// Runs the bot companions on the host: the oracle (<see cref="PuzzleOracle"/>), one mind per fairy
/// (<see cref="BotMind"/>), who is busy with what, and the players' "help" requests (aim at an
/// element or at a bot and press the help button). Clients only send requests and show the prompt.
/// </summary>
public partial class BotDirector : Node
{
    private const float AskRadius = 2.5f;          // how near the aim point an element must be
    private const float CarryHelpAfter = 1.2f;     // a friend pulling at a boulder this long gets help
    private const float CarryHelpRadius = 20f;

    public Game Game { get; set; }
    public PuzzleOracle Oracle { get; } = new();

    private BotMind[] _minds = System.Array.Empty<BotMind>();
    private readonly Dictionary<Affordance, BotMind> _claims = new();
    private readonly Dictionary<FairyCharacter, FairyCharacter> _reserved = new();
    private readonly float[] _pulling = new float[FairyCatalog.Count];
    private readonly List<FairyCharacter> _humans = new();

    public IReadOnlyList<BotMind> Minds => _minds;

    /// <summary>The fairies players drive right now (host).</summary>
    public IReadOnlyList<FairyCharacter> Humans => _humans;

    /// <summary>Every peer, when a level loads: the prompt needs the affordances too.</summary>
    public void OnLevelLoaded(Level level)
    {
        Oracle.Load(level);
        _claims.Clear();
        _reserved.Clear();
        foreach (var fairy in Game.Roster.All)
        {
            fairy.Intent.Clear();
            fairy.Emote.Mood = BotMood.None;
        }
        _minds = Game.Roster.All.Select(f => new BotMind(f, this)).ToArray();
    }

    /// <summary>Host, every physics frame after the follow orders: the bots think and act.</summary>
    public void Think(float dt)
    {
        if (_minds.Length == 0) return;
        _humans.Clear();
        _humans.AddRange(Game.Roster.All.Where(f => !f.IsBot));
        Oracle.Step(dt, _humans);
        OfferCarryHelp(dt);
        foreach (var mind in _minds) mind.Step(dt);
    }

    // ---------------------------------------------------------------- who does what

    public BotMind ClaimedBy(Affordance a) => _claims.GetValueOrDefault(a);
    public void Claim(Affordance a, BotMind mind) => _claims[a] = mind;

    public void Unclaim(Affordance a, BotMind mind)
    {
        if (_claims.GetValueOrDefault(a) == mind) _claims.Remove(a);
    }

    /// <summary>Heavy books Small to throw her: Small stands still until released.</summary>
    public bool TryReserve(FairyCharacter fairy, FairyCharacter by, bool asked = false)
    {
        if (_reserved.TryGetValue(fairy, out var holder) && (holder == by || !asked)) return holder == by;
        if (fairy.IsBot && !(asked ? MindOf(fairy).Interruptible : MindOf(fairy).Available)) return false;
        _reserved[fairy] = by;
        return true;
    }

    public void Release(FairyCharacter fairy, FairyCharacter by)
    {
        if (_reserved.GetValueOrDefault(fairy) == by) _reserved.Remove(fairy);
    }

    public FairyCharacter ReservedBy(FairyCharacter fairy) => _reserved.GetValueOrDefault(fairy);

    private BotMind MindOf(FairyCharacter fairy) => _minds[(int)fairy.Fairy];

    /// <summary>Things a fairy can see are possible before trying (not whether they help).</summary>
    public bool CanAttempt(FairyCharacter bot, Affordance a) => a.CanBeDoneBy(bot.Fairy) && a.Kind switch
    {
        AffordanceKind.ThrowSmall => Game.Roster[FairyType.Small] is { IsBot: true } small && MindOf(small).Available,
        AffordanceKind.Mount => bot.Riding < 0,
        // A stone goes on the bridge's end only once the end is up on this side
        AffordanceKind.CarryStone when a.Element is SwingBridge bridge => bridge.Drop < 0.15f,
        _ => true,
    };

    /// <summary>Whether she can walk (or fly) to where she has to stand. Asked only once hints are strong.</summary>
    public bool CanReach(FairyCharacter bot, Affordance a)
    {
        if (a.Kind is not (AffordanceKind.StandOn or AffordanceKind.Hang or AffordanceKind.Mount or AffordanceKind.Cling)) return true;
        if (Game.Navigation.Polygons == 0) return true;
        var path = Game.Navigation.FindPath(bot.GlobalPosition, a.Spot);
        if (path.Length == 0) return false;
        var end = path[^1];
        var gap = a.Spot - end;
        float flat = new Vector2(gap.X, gap.Z).Length();
        if (a.Element is FlowerSwitch) return flat < 3f; // the low gap is not on the map
        if (flat < 1.5f && Mathf.Abs(gap.Y) < 1.2f) return true;
        bool flyer = bot.Fairy is FairyType.Swift or FairyType.Lantern;
        float reach = bot.Stats.MaxFlyHeight + 0.2f;
        return flyer && flat < 3f && (gap.Y < reach || Oracle.PerchToward(end, a.Spot, reach, Game.Roster.All) != null);
    }

    /// <summary>A player pulling at something too heavy gets the nearest bot strong enough to make up the rest.</summary>
    private void OfferCarryHelp(float dt)
    {
        foreach (var human in Game.Roster.All)
        {
            int i = (int)human.Fairy;
            var heavy = human.Carrying;
            if (human.IsBot || heavy == null || heavy.IsLifted) { _pulling[i] = 0; continue; }
            if ((_pulling[i] += dt) < CarryHelpAfter) continue;
            _pulling[i] = 0; // look again a moment later if still short
            if (_minds.Any(m => m.Task is HelpCarryTask h && h.Object == heavy && m.Me.Carrying != heavy)) continue;
            int missing = heavy.Weight - heavy.Strength;
            // Strong enough helpers are worth calling from further away
            var helper = _minds.Where(m => m.Available && m.Me.Carrying == null &&
                                           m.Me.GlobalPosition.DistanceTo(heavy.GlobalPosition) <
                                           CarryHelpRadius * (m.Me.Stats.Strength >= missing ? 2.5f : 1f))
                .OrderBy(m => m.Me.Stats.Strength >= missing ? 0 : 1)
                .ThenBy(m => m.Me.GlobalPosition.DistanceTo(heavy.GlobalPosition)).FirstOrDefault();
            if (helper == null) continue;
            GD.Print($"Bot {helper.Me.Stats.DisplayName}: goes to help carry the {heavy.DisplayName.ToLowerInvariant()}");
            helper.HelpCarry(heavy, human);
        }
    }

    // ---------------------------------------------------------------- help requests

    public void HandleSlotInput(LocalSlot slot)
    {
        if (slot.Rig.Target == null || !slot.Controls.Consume(GameAction.Help)) return;
        int bot = slot.Rig.Highlighted != null ? (int)slot.Rig.Highlighted.Fairy : -1;
        if (Game.IsServer) Ask(slot.Id, bot, slot.Rig.AimPoint);
        else RpcId(1, nameof(RequestHelp), PlayerId.SeatOf(slot.Id), bot, slot.Rig.AimPoint);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestHelp(int seat, int bot, Vector3 point) => Ask(PlayerId.OfSender(this, seat), bot, point);

    /// <summary>Host: aimed at a bot, she comes over; aimed at an element, the best free bot sees to it.</summary>
    public void Ask(long sender, int bot, Vector3 point)
    {
        var player = Game.Roster.FairyOf(sender);
        if (!Game.IsServer || player == null || _minds.Length == 0 || !point.IsFinite()) return;
        if (bot >= 0 && bot < _minds.Length)
        {
            if (Game.Roster.IsBot(bot)) _minds[bot].ComeHelp(player);
            return;
        }
        var near = Oracle.All.Where(a => !a.IsDone && PuzzleOracle.Distance(a, point) < AskRadius).OrderBy(a => PuzzleOracle.Distance(a, point));
        foreach (var a in near)
        {
            var helper = _minds.Where(m => m.Me.IsBot && CanAttempt(m.Me, a) && ReservedBy(m.Me) == null && CanReach(m.Me, a))
                .Where(m => a.Kind != AffordanceKind.ThrowSmall || CanThrowSmall(sender))
                .OrderBy(m => m.Available ? 0 : 1).ThenBy(m => m.Me.GlobalPosition.DistanceTo(point)).FirstOrDefault();
            if (helper == null) continue;
            helper.Command(a, player);
            CallAbove(a, player, helper);
            return;
        }
        // It is the player's own part: a friend takes the one that goes with it
        if (near.Any(a => a.CanBeDoneBy(player.Fairy) && CallAbove(a, player, null))) return;
        // Nothing (doable) there: the nearest free bot comes over and looks around
        var nearest = _minds.Where(m => m.Available).OrderBy(m => m.Me.GlobalPosition.DistanceTo(player.GlobalPosition)).FirstOrDefault();
        if (nearest != null) nearest.ComeHelp(player);
        else GD.Print("Bots: nobody is free to help");
    }

    /// <summary>
    /// A branch or a seed is there for somebody else: a free friend sees to what it leads to (the flower Irupe
    /// lights, the chest on a pillar), or to what must come before that (the gourd that waters the flower).
    /// </summary>
    private bool CallAbove(Affordance mark, FairyCharacter player, BotMind grower)
    {
        if (mark.Element is not (GrowBranch or GrowPlant)) return false;
        foreach (var a in Oracle.Above(mark))
        {
            if (a.Kind == AffordanceKind.ThrowAt && grower != null) continue; // asked for the branch, not for the whole puzzle
            var friend = _minds.Where(m => m != grower && m.Me.IsBot && CanAttempt(m.Me, a) && ReservedBy(m.Me) == null &&
                                          (m.Task?.Target == a || m.Available)) // never away from what a player asked of her
                .OrderBy(m => m.Task?.Target == a ? 0 : 1).ThenBy(m => m.Me.GlobalPosition.DistanceTo(a.Spot)).FirstOrDefault();
            if (friend == null) continue;
            if (friend.Task?.Target != a) friend.Command(a, player);
            return true;
        }
        return false;
    }

    /// <summary>A bot needs another for her own task. True when she comes, or is at it already.</summary>
    public bool CallPartner(FairyType who, Affordance a, FairyCharacter by, bool asked)
    {
        var mind = _minds[(int)who];
        if (!mind.Me.IsBot || mind.Task?.Target == a) return false;
        if (ReservedBy(mind.Me) != null || !(asked ? mind.Interruptible : mind.Available)) return false;
        mind.Command(a, by);
        return true;
    }

    /// <summary>The bot she called is no longer needed there.</summary>
    public void Dismiss(FairyType who, Node3D element)
    {
        if (_minds[(int)who] is { Me.IsBot: true } mind && mind.Task?.Target?.Element == element) mind.Dismiss();
    }

    /// <summary>Heavy may throw Small when Small is a free bot, or the player asking to be thrown.</summary>
    private bool CanThrowSmall(long sender)
    {
        var small = Game.Roster[FairyType.Small];
        return small.IsBot ? MindOf(small).Interruptible : Game.Roster.IsControlledBy((int)FairyType.Small, sender);
    }

    /// <summary>The help prompt while aiming at an element a friend could act on, or null.</summary>
    public string HintFor(LocalSlot slot)
    {
        if (slot.Rig.Highlighted != null || slot.Rig.Target == null) return null;
        if (!Game.Roster.All.Any(f => f.IsBot)) return null;
        var point = slot.Rig.AimPoint;
        var a = Oracle.At(point, AskRadius);
        return a == null || a.IsDone ? null : Loc.T("{0}: ask a friend to help with the {1}", Bindings.Hint(InputSetup.Help), Loc.T(a.Label));
    }
}
