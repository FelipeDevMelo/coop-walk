using Godot;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--fallen-test" (mandacaru level, hosting as Heavy): the fallen cactus across the palisade. From the south it is
/// shut to everyone; from the north the flower opens only with Sumare and Irupe's light together, the
/// moth does not let her linger, and Jaru's weight opens the lid for good.
/// </summary>
public partial class FallenTest : LevelOneTest
{
    protected override string Label => "Fallen test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy == FairyType.Heavy;

    private static readonly Vector2 Middle = new(FallenCactus.X, 0);

    protected override async Task Run()
    {
        await Wait(1.5);
        await ShutFromTheSouth();
        await TheFlower();
        await TheLid();
        GetTree().Quit();
    }

    private async Task ShutFromTheSouth()
    {
        Scatter();
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            bool past = false;
            void Look() => past |= Me.GlobalPosition.Z < FallenCactus.South - 1.2f && Me.GlobalPosition.Y < FallenCactus.Ground + 4 && Mathf.Abs(Me.GlobalPosition.X - FallenCactus.X) < 2.2f ||
                                   Me.GlobalPosition.Z < Terrain.PalisadeZ - 1;
            foreach (float side in new[] { 0f, 1.9f })
            {
                Place(Me, FallenCactus.At(side, FallenCactus.South + 3, 0.3f));
                await Wait(1.6);
                await Fly(FallenCactus.At(side, -230), 3, Look);
            }
            // From the top of the trunk, against the thicket
            Place(Me, FallenCactus.At(0, -196, 5.6f));
            await Wait(1.6);
            await Fly(FallenCactus.At(0, -230), 4, Look);
            Report($"from the south {Me.Stats.DisplayName} gets neither in nor past", !past);
            Game.Roster.SwapToNextBot(Game.Locals.Slots[0]);
            await Wait(0.2);
        }
    }

    private async Task TheFlower()
    {
        var flower = Get<FlowerSwitch>("FallenFlower");
        var lantern = Game.Roster[FairyType.Lantern];
        await Become(FairyType.Heavy);
        Scatter();
        Place(Me, Terrain.On(-22, -222) + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("a path leads from the trail to its open end", await Walk(20, new(-38, -229), new(-56, -231), new(-64, -227), new(-64, -220)));

        await Become(FairyType.Lantern);
        Place(Me, FallenCactus.At(0.5f, -213, 0.3f));
        await Wait(0.5);
        await Walk(1.5, new Vector2(FallenCactus.Burrow.X, FallenCactus.Burrow.Z));
        Report("Irupe does not fit in the arm", Me.GlobalPosition.X > FallenCactus.X - 2.2f);

        await Become(FairyType.Small);
        Place(Game.Roster[FairyType.Lantern], FallenCactus.At(0.8f, -219, 0.3f));
        Place(Me, FallenCactus.At(0.5f, -213, 0.3f));
        await Wait(0.5);
        await Walk(4, new Vector2(FallenCactus.Burrow.X + 0.3f, FallenCactus.Burrow.Z));
        await Wait(0.5);
        Report("Sumare does, but in the dark the flower stays shut", Me.GlobalPosition.X < FallenCactus.X - 2.6f && !flower.On);

        await Become(FairyType.Lantern); // Sumare waits by the flower
        Place(Me, FallenCactus.At(0.8f, -216, 0.3f));
        await Wait(0.5);
        Input.ActionPress(InputSetup.Magic);
        await Until(() => flower.On, 2);
        Report("in Irupe's light it opens for her", flower.On);
        double took = 0;
        for (; took < 10 && lantern.GlobalPosition.DistanceTo(FallenCactus.At(0.8f, -216)) < 4; took += 0.1) await Wait(0.1);
        Input.ActionRelease(InputSetup.Magic);
        Report($"the moth sends her out if she lingers ({took:0.0}s)", took is > 1.5 and < 10);
        Report("the flower alone does not open the lid", !Get<Door>("FallenLid").Open);
    }

    private async Task TheLid()
    {
        var lid = Get<Door>("FallenLid");
        var chest = Get<TreasureChest>("FallenChest");
        Place(Me, FallenCactus.At(-1, -190, 0.3f));
        await Wait(0.5);
        Input.ActionPress(InputSetup.Magic);
        await Wait(0.4);
        Input.ActionRelease(InputSetup.Magic);
        Report("her light shows the chest", !chest.Veiled);

        await Become(FairyType.Heavy);
        Place(Me, FallenCactus.At(0, -220, 0.3f));
        await Wait(0.5);
        await Walk(12, new Vector2(FallenCactus.X, -200), new Vector2(FallenCactus.X, -197));
        await Walk(1, new Vector2(FallenCactus.X + 0.6f, -197));
        Report("the chest opens", chest.Opened);
        await Walk(4, new Vector2(FallenCactus.X - 0.3f, -195), new Vector2(FallenCactus.Rope.X, FallenCactus.Rope.Z));
        Input.ActionPress(InputSetup.Magic);
        await Wait(1.6);
        bool hung = Me.Hanging;
        Input.ActionRelease(InputSetup.Magic);
        await Wait(6);
        Report("Jaru's weight on the root opens the lid, for good", hung && lid.Open);
        Report("the way goes through to the trail", await Walk(30, new(-64, -183), new(-60, -174), new(-34, -171), new(-10, -176), new(0, -178)));
        Place(Me, FallenCactus.At(0, -183, 0.3f));
        await Wait(0.5);
        Report("and back", await Walk(14, new Vector2(-64, -200), new Vector2(-64, -226)));
    }

    private void Scatter()
    {
        foreach (var fairy in Game.Roster.All)
        {
            fairy.FollowTarget = null;
            if (fairy != Me) Place(fairy, Terrain.OnPath(-20 + 3 * (int)fairy.Fairy) + Vector3.Up * 0.3f);
        }
    }
}
