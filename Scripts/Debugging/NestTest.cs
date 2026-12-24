using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--nest-test" (mandacaru level, hosting as Lantern): the first puzzle of the colossus' climb. No fairy
/// gets past the withered steps alone, Small does not reach the nest in the dark; then Lantern lights the
/// lily pads, Small (a bot she asks) crosses to the flower, and the steps grow back for everyone.
/// </summary>
public partial class NestTest : TestScenario
{
    protected override string Label => "Nest test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy == FairyType.Lantern;

    private FairyCharacter Me => Game.Locals.Primary.Target;
    private T Get<T>(string name) where T : Node => Game.Levels.Current.GetNode<T>(name);

    protected override async Task Run()
    {
        var foot = Get<Colossus>("Colossus").GlobalPosition;
        var steps = Get<Door>("NestSteps");
        var flower = Get<FlowerSwitch>("NestFlower");
        var checkpoint = Get<Checkpoint>("CheckpointNest");
        var landing = foot + Nest.Landing + Vector3.Up * 0.3f;
        var beyond = foot + Climb.StepTop(Nest.LastMissing + 1);
        await Wait(1.5);

        // Alone: from the last good step, and from the nest's roof, toward the first step past the gap
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            foreach (var other in Game.Roster.All.Where(f => f != Me)) Place(other, Terrain.OnPath(-215 + 3 * (int)other.Fairy) + Vector3.Up * 0.3f);
            bool passed = false;
            foreach (var from in new[] { foot + Climb.StepTop(Nest.FirstMissing - 1), foot + Nest.Stump + new Vector3(-1.5f, 3f, 0) })
            {
                Place(Me, from + Vector3.Up * 0.4f);
                await Wait(1.6);
                await Fly(() => beyond, 5);
                passed |= Me.IsOnFloor() && Me.GlobalPosition.Y > beyond.Y - 1;
            }
            Report($"{Me.Stats.DisplayName} alone stays below the withered steps", !passed);
            if (Me.Fairy == FairyType.Small)
            {
                Place(Me, landing);
                await Wait(1.6);
                await Fly(() => flower.GlobalPosition, 4);
                Report("Small does not reach the nest in the dark", !flower.On && Me.GlobalPosition.Y < (foot + Nest.Stump).Y - 0.3f);
            }
            Game.Roster.SwapToNextBot(Game.Locals.Slots[0]);
            await Wait(0.3);
        }

        var small = Game.Roster[FairyType.Small];
        Place(Me, landing + Vector3.Left * 1.5f);
        Place(small, landing + Vector3.Right * 0.8f);
        await Wait(1.5);
        Place(Me, landing + Vector3.Left * 1.5f);
        await Wait(0.5);
        Report("the checkpoint waits for the steps", !checkpoint.Activated);
        Look(flower.GlobalPosition);
        Game.Bots.Ask(Game.Locals.Slots[0].Id, -1, flower.GlobalPosition);
        double took = 0;
        while (!flower.On && took < 60)
        {
            // Shine until spent, breathe, shine again: what a player does
            Input.ActionPress(InputSetup.Magic);
            took += await Until(() => flower.On || Me.Energy < 0.1f, 5);
            Input.ActionRelease(InputSetup.Magic);
            took += await Until(() => flower.On || Me.Energy > 2.8f, 6);
            if (!flower.On) Game.Bots.Ask(Game.Locals.Slots[0].Id, -1, flower.GlobalPosition);
        }
        Report($"Sumare crosses the lily pads to the flower ({took:0}s)", flower.On);
        await Until(() => steps.Open, 2);
        await Wait(4.5);
        Report("the withered steps grow back", steps.Open);
        Report("the colossus' foot heals", Get<HealingZone>("HealColossus").Healed);
        Place(Me, landing);
        await Wait(0.5);
        Report("the landing's checkpoint counts", checkpoint.Activated);

        // The bots' map is baked again in real time: this run's clock may be much faster
        var up = foot + Climb.StepTop(Nest.LastMissing + 3);
        var heavy = Game.Roster[FairyType.Heavy];
        Place(heavy, landing + Vector3.Back * 1.5f);
        await Wait(1);
        bool Leads() => Game.Navigation.FindPath(heavy.GlobalPosition, up) is { Length: > 1 } path && path[^1].DistanceTo(up) < 1.5f;
        ulong start = Time.GetTicksMsec();
        while (!Leads() && Time.GetTicksMsec() - start < 20000) await Wait(0.5);
        Report("the bots' map leads past them", Leads());
        Place(Me, up + Vector3.Up * 0.3f);
        Game.Bots.Ask(Game.Locals.Slots[0].Id, (int)FairyType.Heavy, up);
        took = await Until(() => heavy.GlobalPosition.Y > beyond.Y - 0.3f, 40);
        Report($"a friend climbs them by herself ({took:0}s)", heavy.GlobalPosition.Y > beyond.Y - 0.3f);
        GetTree().Quit();
    }

    private void Look(Vector3 at)
    {
        var to = at - Me.GlobalPosition;
        Game.Locals.Primary.SetLook(Mathf.Atan2(-to.X, -to.Z), 0);
    }

    /// <summary>Jumps, holds flight and pushes toward a point the whole time.</summary>
    private async Task Fly(Func<Vector3> at, double seconds)
    {
        Look(at());
        Input.ActionPress(InputSetup.MoveForward);
        await Tap(InputSetup.Jump);
        await Wait(0.1);
        Input.ActionPress(InputSetup.Jump);
        for (double t = 0; t < seconds; t += 0.05)
        {
            Look(at());
            await Wait(0.05);
        }
        Input.ActionRelease(InputSetup.Jump);
        Input.ActionRelease(InputSetup.MoveForward);
        await Wait(0.5);
    }

    private async Task<double> Until(Func<bool> done, double seconds)
    {
        double t = 0;
        for (; t < seconds && !done(); t += 0.1) await Wait(0.1);
        return t;
    }
}
