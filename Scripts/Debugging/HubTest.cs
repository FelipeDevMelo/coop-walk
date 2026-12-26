using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--hub-test" (forest level, hosting): checks that Level 1 is joined to the hub (the trail through the
/// gap in the cliffs has ground under it and comes out on the Mandacaru overlook), then teleports the player's
/// fairy to the sprout on the colossus and back to the Mother Tree, where carrying it plants it.
/// Then the same for the ancient seeds of the two chests off the trail.
/// </summary>
public partial class HubTest : LevelOneTest
{
    protected override string Label => "Hub test";
    protected override bool CanStart => Game.Levels.CurrentId == "forest" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var level = Game.Levels.Current;
        var sprout = level.GetNode<Sprout>("Mandacaru/Sprout");
        var spot = level.GetNode<PlantingSpot>("PlantingSpot");
        var fairy = Game.Locals.Primary.Target;
        await Wait(1);

        Report("the way north leads onto the Level 1 overlook", GroundToTheNorth(fairy));

        fairy.GlobalPosition = spot.GlobalPosition + Vector3.Up * 0.2f;
        await Wait(0.5);
        bool emptyHanded = !spot.Planted;
        fairy.GlobalPosition = sprout.GlobalPosition + Vector3.Up * 0.1f;
        await Wait(1);
        fairy.GlobalPosition = spot.GlobalPosition + Vector3.Up * 0.2f;
        await Wait(0.5);
        Report("planting the sprout", emptyHanded && sprout.IsCollected && spot.Planted);

        foreach (var (bedName, chestName) in new[] { ("CaveSeedBed", "CaveChest"), ("LajedoSeedBed", "LajedoChest"), ("SpringSeedBed", "SpringChest"), ("FallenSeedBed", "FallenChest") })
        {
            var bed = level.GetNode<SeedBed>(bedName);
            var chest = level.GetNode<TreasureChest>($"Mandacaru/{chestName}");
            await StepInto(fairy, bed);
            bool bare = !bed.Planted;
            chest.Veiled = false;
            fairy.GlobalPosition = chest.GlobalPosition + chest.GlobalBasis.Z * 0.8f + Vector3.Up * 0.2f;
            await Wait(0.5);
            bool waits = chest.Opened && bed.Waiting;
            await StepInto(fairy, bed);
            Report($"{bedName} takes the seed of its chest only", bare && waits && bed.Planted);
        }
        await TheNookChest(level);
        await TheNook(level);
        await TheHollow(level);
    }

    /// <summary>Only Jaru can pull the nook's rope, so its gate must never shut her in; behind anyone else it does close.</summary>
    private async Task TheNook(Node level)
    {
        var gate = level.GetNode<Door>("NookGate");
        var rope = level.GetNode<PullRope>("NookRope");
        gate.Latched = false; // the sprout has opened every gate for good
        await Become(FairyType.Heavy);
        var inside = new Vector2(gate.GlobalPosition.X + 1.6f, gate.GlobalPosition.Z);
        var outside = new Vector2(gate.GlobalPosition.X - 2.5f, gate.GlobalPosition.Z);
        async Task PullAndLetGo()
        {
            Place(Me, rope.GlobalPosition + Vector3.Up * 0.1f);
            await Wait(0.3);
            Input.ActionPress(InputSetup.Magic);
            await Wait(2);
            Input.ActionRelease(InputSetup.Magic);
        }
        await Until(() => !gate.Open, 6);
        bool shut = !gate.Open;
        await PullAndLetGo();
        bool ran = await Walk(4, inside);
        await Wait(5);
        bool stays = gate.Open && !rope.IsActive;
        bool left = await Walk(4, outside);
        await Wait(2);
        Report("the nook's gate waits for Jaru to come out, then closes", shut && ran && stays && left && !gate.Open);
        if (!stays || !left) GD.Print($"{Label}: shut {shut} ran {ran} stays {stays} left {left} open {gate.Open} at {Me.GlobalPosition}");
    }

    /// <summary>The warm-up's chest: nothing there until Irupe shines, then it opens at a touch like any other.</summary>
    private async Task TheNookChest(Node level)
    {
        var chest = level.GetNode<TreasureChest>("NookChest");
        await Become(FairyType.Lantern);
        Place(Me, chest.GlobalTransform * new Vector3(0, 0.2f, 0.9f));
        await Wait(0.5);
        bool unseen = chest.Veiled && !chest.Visible && !chest.Opened;
        Input.ActionPress(InputSetup.Magic);
        await Wait(1);
        Input.ActionRelease(InputSetup.Magic);
        Report("Irupe's light finds the chest in the nook, and it opens at a touch", unseen && chest.Visible && chest.Opened);
        Place(Me, chest.GlobalPosition + new Vector3(-6, 0.2f, 6)); // out of Jaru's way in the nook
    }

    /// <summary>The hollow in the trunk: only from Jaru's head, and she clings only once her spines have grown.</summary>
    private async Task TheHollow(Node level)
    {
        var vine = level.GetNode<ClingSurface>("TreeSpines");
        var chest = level.GetNode<TreasureChest>("HollowChest");
        var foot = vine.GlobalTransform * new Vector3(0, 0.2f, 1.4f);
        async Task<bool> Clings()
        {
            await Become(FairyType.Heavy);
            Place(Me, foot);
            Turn(vine.GlobalPosition);
            Input.ActionPress(InputSetup.MoveForward);
            await Wait(0.3);
            Input.ActionPress(InputSetup.Magic);
            await Wait(1.2);
            bool holds = Me.Clinging;
            Input.ActionRelease(InputSetup.MoveForward);
            return holds;
        }
        bool early = await Clings();
        Input.ActionRelease(InputSetup.Magic);
        await Become(FairyType.Lantern);
        Place(Me, vine.GlobalTransform * new Vector3(4, 0.2f, 3));
        await Wait(1.8);
        await FlyTo(chest.GlobalPosition, 5);
        Report("the hollow in the trunk is out of reach at first", !early && !chest.Opened);

        level.GetNode<SpineFruit>("Mandacaru/SpineFruit").Stage = SpineFruit.Stages.Eaten;
        bool holds = await Clings();
        var heavy = Me;
        await Become(FairyType.Lantern); // Jaru stays where she holds on
        Input.ActionRelease(InputSetup.Magic);
        Place(Me, vine.GlobalTransform * new Vector3(0.4f, 0.2f, 3.6f));
        await Wait(1.8);
        await FlyTo(heavy.GlobalPosition + Vector3.Up * heavy.BodyHeight, 5);
        bool rests = heavy.Clinging && Me.IsOnFloor() && Me.GlobalPosition.Y > heavy.GlobalPosition.Y + 1.5f;
        await Wait(1.8);
        await FlyTo(chest.GlobalPosition, 6);
        Report("with grown spines Jaru clings, and from her head a friend gets there", holds && rests && chest.Opened);
        if (!chest.Opened) GD.Print($"{Label}: {holds} {rests} heavy {heavy.GlobalPosition} me {Me.GlobalPosition} chest {chest.GlobalPosition}");
    }

    /// <summary>Walks in from the open side, so a root or stone in the way would fail.</summary>
    private async Task StepInto(FairyCharacter fairy, SeedBed bed)
    {
        Place(fairy, bed.GlobalTransform * new Vector3(0, 0.2f, 4), bed.GlobalRotation.Y);
        Game.Locals.Primary.SetLook(bed.GlobalRotation.Y, 0);
        await Wait(0.2);
        Input.ActionPress(InputSetup.MoveForward);
        await Wait(1);
        Input.ActionRelease(InputSetup.MoveForward);
        await Wait(0.3);
    }

    /// <summary>Ground within a step of the hub's floor all the way from the clearing out onto the overlook.</summary>
    private static bool GroundToTheNorth(FairyCharacter fairy)
    {
        var space = fairy.GetWorld3D().DirectSpaceState;
        for (float z = 16; z >= -4; z -= 1)
        {
            var query = PhysicsRayQueryParameters3D.Create(new Vector3(0, 3, z), new Vector3(0, -3, z));
            query.Exclude = new Godot.Collections.Array<Rid> { fairy.GetRid() };
            var hit = space.IntersectRay(query);
            if (hit.Count == 0 || Mathf.Abs(((Vector3)hit["position"]).Y) > 0.6f)
            {
                GD.Print($"Hub test: no level ground at z={z}");
                return false;
            }
        }
        return true;
    }
}
