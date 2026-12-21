using Godot;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--juice-test" (test course, hosting; with --wait-client it starts once a client has joined): every fairy jumps, lands and flies on flat ground, and the feel around it
/// has to happen: dust, a squash that settles, her own sounds (logged as "Sfx: jump_swift" and so on, which the smoke
/// test looks for), Jaru's landing shaking the camera and Ipe's dash widening the view, both fading away again.
/// </summary>
public partial class JuiceTest : TestScenario
{
    protected override string Label => "Juice test";
    protected override bool CanStart => Game.Levels.Current != null && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var slot = Game.Locals.Slots[0];
        // With --wait-client the test starts once a client has joined, so it sees the fairies as remote ones
        if (OS.GetCmdlineUserArgs().Contains("--wait-client"))
        {
            while (Multiplayer.GetPeers().Length == 0) await Wait(0.2);
            await Wait(3);
        }
        var spot = Game.Levels.Current.SpawnPoint + new Vector3(0, 0.2f, 3);
        await Wait(1);

        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var me = slot.Rig.Target;
            string name = me.Stats.DisplayName;
            var juice = me.GetNode<FairyJuice>("Juice");
            Place(me, spot + new Vector3(i * 3 - 4.5f, 0, 0)); // the fairies before her stand where they were left
            await Wait(0.8);
            int takeoffs = juice.Takeoffs, landings = juice.Landings, bursts = juice.DustBursts;

            // A full jump, then wait for the landing, watching how far the model is deformed and the camera shaken
            float deformed = 0, shaken = 0;
            Input.ActionPress(InputSetup.Jump);
            for (int f = 0; f < 90; f++)
            {
                if (f == 30) Input.ActionRelease(InputSetup.Jump);
                await Wait(1.0 / 60);
                deformed = Mathf.Max(deformed, Mathf.Abs(juice.Squash));
                shaken = Mathf.Max(shaken, slot.Rig.ShakeNow);
            }
            Input.ActionRelease(InputSetup.Jump);
            await Wait(1);
            GD.Print($"{Label}: {name}: takeoffs {juice.Takeoffs - takeoffs}, landings {juice.Landings - landings}, dust bursts {juice.DustBursts - bursts}, deformed {deformed:0.00}, y {me.GlobalPosition.Y:0.00}");
            Report($"{name} takes off and lands with dust", juice.Takeoffs == takeoffs + 1 && juice.Landings == landings + 1 && juice.DustBursts >= bursts + 2);
            Report($"{name}'s model squashes and settles", deformed > 0.05f && juice.Squash == 0);
            if (me.Fairy == FairyType.Heavy)
                Report("Heavy's landing shakes the camera, which settles", shaken > 0.01f && slot.Rig.ShakeNow == 0);
            else Report($"{name}'s soft landing leaves the camera still", shaken == 0);

            // Flight: press, let go, press and hold in the air
            int flights = juice.Flights;
            Input.ActionPress(InputSetup.Jump);
            await Wait(0.15);
            Input.ActionRelease(InputSetup.Jump);
            await Wait(0.1);
            Input.ActionPress(InputSetup.Jump);
            await Wait(0.6);
            Report($"{name}'s flight starts with a puff", juice.Flights == flights + 1);

            if (me.Fairy == FairyType.Swift)
            {
                float kick = 0;
                Input.ActionPress(InputSetup.Throw);
                for (int f = 0; f < 20; f++) { await Wait(1.0 / 60); kick = Mathf.Max(kick, slot.Rig.FovKickNow); }
                Input.ActionRelease(InputSetup.Throw);
                await Wait(1);
                Report("Swift's dash widens the view, which eases back", kick > 4f && slot.Rig.FovKickNow == 0);
            }
            Input.ActionRelease(InputSetup.Jump);
            await Wait(3);

            Game.Roster.SwapToNextBot(slot);
            await Wait(0.5);
        }
    }
}
