using Godot;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--mandacaru-test" (mandacaru level, hosting as Heavy): ground along the trail, the valley's
/// tutorial pieces (chest, sleeping frog, gourd), the bridge puzzle with the bot fairies acting it
/// out, and the sprout on the colossus.
/// </summary>
public partial class MandacaruTest : TestScenario
{
    protected override string Label => "Mandacaru test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var level = Game.Levels.Current;
        var me = Game.Locals.Primary.Target;
        await Wait(1);

        Report("ground along the trail", GroundAlongTrail(me));

        var chest = level.GetNode<TreasureChest>("Chest");
        Place(me, chest.GlobalPosition + new Vector3(0, 0.3f, 1.6f));
        await Wait(1);
        Report("chest opens on the pillar", chest.Opened);

        var frog = level.GetNode<AnimalMount>("SleepyFrog");
        var lantern = Game.Roster[FairyType.Lantern];
        Place(lantern, frog.GlobalPosition + new Vector3(-4, 0.3f, 0));
        await Wait(0.5);
        bool slept = frog.Asleep;
        lantern.MagicActive = true;
        await Wait(0.5);
        lantern.MagicActive = false;
        Report("light wakes the frog", slept && !frog.Asleep);

        // Small rides it, as a bot, and the tongue does the rest
        var small = Game.Roster[FairyType.Small];
        int index = GetTree().GetNodesInGroup(AnimalMount.Group).OfType<AnimalMount>().ToList().IndexOf(frog);
        var gourd = level.GetNode<Gourd>("Gourd");
        Place(small, gourd.GlobalPosition + new Vector3(0, -gourd.GlobalPosition.Y + Terrain.Height(gourd.GlobalPosition.X, gourd.GlobalPosition.Z - 8) + 0.3f, -8));
        small.Riding = index;
        await Lick(small, gourd.GrabPoint, 1.5);
        Report("tongue breaks the gourd", gourd.Broken);
        gourd.Broken = false; // whole again for the next check

        var bridge = level.GetNode<SwingBridge>("Bridge");
        Report("tongue catches the knots and nothing else",
            TongueTarget.Catching(this, bridge.GrabPoint) == bridge && TongueTarget.Catching(this, gourd.GrabPoint) == gourd &&
            TongueTarget.Catching(this, bridge.GlobalPosition + Vector3.Down * 3) == null && TongueTarget.Catching(this, frog.GlobalPosition) == null);
        // A fairy past the canyon before the bridge is locked (thrown over it) must not move the respawn
        var canyonCheckpoint = level.GetNode<Checkpoint>("CheckpointCanyon");
        Place(lantern, canyonCheckpoint.GlobalPosition + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("canyon checkpoint waits for the bridge", !canyonCheckpoint.Activated);

        var edge = Terrain.OnPath(Terrain.CanyonSouth + 3.5f) + Vector3.Up * 0.3f;
        Place(small, edge);
        await Wait(0.3);
        small.MagicAim = bridge.GrabPoint;
        small.MagicActive = small.Reeling = true;
        await Wait(5);
        bool raised = bridge.Drop < 0.01f;
        small.Reeling = false;
        await Wait(1.5);
        Report("stuck tongue holds the bridge up", raised && bridge.Drop < 0.01f);
        small.MagicActive = false;
        await Wait(2);
        Report("bridge falls back when let go", bridge.Drop > 0.9f && !bridge.Locked);

        small.MagicAim = bridge.GrabPoint;
        small.MagicActive = small.Reeling = true;
        await Wait(5);
        var stone = level.GetNode<HeavyObject>("StoneBridge");
        stone.GlobalPosition = bridge.GrabPoint + Vector3.Up * 1.2f - bridge.GlobalBasis.Z * 1.5f;
        stone.Velocity = Vector3.Zero;
        await Wait(1.5);
        small.MagicActive = small.Reeling = false;
        small.Riding = -1;
        await Wait(2);
        Report("stone locks the bridge", bridge.Locked && bridge.Drop < 0.01f);
        await Wait(0.5); // the lantern still stands in it
        Report("canyon checkpoint counts once the bridge is locked", canyonCheckpoint.Activated);

        var middle = (bridge.GlobalPosition + bridge.GrabPoint) / 2;
        var space = me.GetWorld3D().DirectSpaceState;
        var deck = space.IntersectRay(PhysicsRayQueryParameters3D.Create(middle + Vector3.Up * 3, middle + Vector3.Down * 3));
        Report("bridge deck is walkable", deck.Count > 0);

        var sprout = level.GetNode<Sprout>("Sprout");
        Place(me, sprout.GlobalPosition + new Vector3(0, 0.3f, 5));
        await Wait(1.5);
        bool stands = me.IsOnFloor() && Mathf.Abs(me.GlobalPosition.Y - sprout.GlobalPosition.Y) < 0.6f;
        Report("standing on the crown", stands && !sprout.IsCollected);
        Place(me, sprout.GlobalPosition + Vector3.Up * 0.2f);
        await Wait(1);
        Report("sprout collected on the crown", sprout.IsCollected);
    }

    private async Task Lick(FairyCharacter small, Vector3 at, double seconds)
    {
        await Wait(0.3);
        small.MagicAim = at;
        small.MagicActive = small.Reeling = true;
        await Wait(seconds);
        small.MagicActive = small.Reeling = false;
        await Wait(0.3);
    }

    private bool GroundAlongTrail(FairyCharacter me)
    {
        var space = me.GetWorld3D().DirectSpaceState;
        bool ground = true;
        for (float z = 4; z > -240; z -= 2)
        {
            if (z < Terrain.CanyonSouth + 1 && z > Terrain.CanyonNorth - 1) continue;
            var at = new Vector3(Terrain.PathX(z), 60, z);
            if (space.IntersectRay(PhysicsRayQueryParameters3D.Create(at, at + Vector3.Down * 62)).Count > 0) continue;
            GD.Print($"{Label}: no ground at z={z}");
            ground = false;
        }
        return ground;
    }
}
