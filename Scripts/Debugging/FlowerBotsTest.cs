using Godot;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--flower-test" (mandacaru level, hosting as Swift or Heavy): what the bots make of a request at the old mandacaru.
/// As Ipe, who grows the branch herself, a friend does the part that goes with it: Jaru the gourd, if it was
/// forgotten, then Irupe the flower. As Jaru, one request at the flower has Irupe and Ipe work together.
/// </summary>
public partial class FlowerBotsTest : LevelOneTest
{
    protected override string Label => "Flower test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy is FairyType.Swift or FairyType.Heavy;

    protected override async Task Run()
    {
        var gourd = Get<Jar>("OldGourd");
        var flower = Get<NightFlower>("OldFlower");
        var branch = Get<GrowBranch>("OldBranch");
        long me = Game.Locals.Slots[0].Id;
        await Wait(1.5);
        foreach (var fairy in Game.Roster.All) Place(fairy, OldMandacaru.Foot + new Vector3(3 * (int)fairy.Fairy - 2, 0.3f, 9));
        await Wait(0.5);

        if (Me.Fairy == FairyType.Swift)
        {
            // The wrong order: the mark before the gourd
            Game.Bots.Ask(me, -1, branch.GlobalPosition);
            await Until(() => gourd.Broken, 50);
            Report("asked at the mark too early, Jaru breaks the gourd first", gourd.Broken && flower.Calls);
            Place(Me, OldMandacaru.Foot + new Vector3(8, 0.3f, 5));
            await Wait(2);
            Game.Bots.Ask(me, -1, branch.GlobalPosition);
            for (int i = 0; i < 40; i++)
            {
                var to = (branch.GlobalPosition - Game.Locals.Primary.Eye).Normalized();
                Game.Locals.Primary.SetLook(Mathf.Atan2(-to.X, -to.Z), Mathf.Asin(to.Y));
                await Wait(0.03);
            }
            Input.ActionPress(InputSetup.Magic);
            await Until(() => flower.Pollinated, 14);
            Input.ActionRelease(InputSetup.Magic);
            GD.Print($"{Label}: branch {branch.Extension:0.0}, Irupe at {Game.Roster[FairyType.Lantern].GlobalPosition - OldMandacaru.Foot}");
            Report("while Ipe holds the branch, Irupe flies up and lights the flower", flower.Pollinated);
        }
        else
        {
            gourd.Broken = true;
            await Wait(1);
            Game.Bots.Ask(me, -1, flower.GlobalPosition);
            await Until(() => flower.Pollinated, 45);
            Report("asked at the flower, Irupe and Ipe do it together", flower.Pollinated);
            await Wait(2);
            Report("and Ipe lets the branch go", !Game.Roster[FairyType.Swift].MagicActive);
        }
        GetTree().Quit();
    }
}
