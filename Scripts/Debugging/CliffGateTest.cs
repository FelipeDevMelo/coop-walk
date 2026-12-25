using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--cliff-gate-test" (mandacaru level, hosting as Lantern): Level 1's two big puzzles, played by one
/// player with real input and three bots she asks for help. First what must not work (every fairy alone
/// at the cliff, Irupe with only half of her friends), then the cliff's stair, the palisade's gate, their
/// checkpoints and the stretches that heal.
/// </summary>
public partial class CliffGateTest : TestScenario
{
    protected override string Label => "Cliff gate test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy == FairyType.Lantern;

    private const float PlateauY = Terrain.FarShelf + Terrain.PlateauHeight;

    private Node Level1 => Game.Levels.Current;
    private FairyCharacter Me => Game.Locals.Primary.Target;
    private FairyCharacter Heavy => Game.Roster[FairyType.Heavy];
    private T Get<T>(string name) where T : Node => Level1.GetNode<T>(name);

    protected override async Task Run()
    {
        await Wait(1.5);
        await NobodyAlone();
        Get<SpineFruit>("SpineFruit").Stage = SpineFruit.Stages.Eaten; // Jaru has been to the old mandacaru
        await TheCliff();
        await TheGate();
        GetTree().Quit();
    }

    /// <summary>Every fairy pushes and flies against the face, from the mound and beside it.</summary>
    private async Task NobodyAlone()
    {
        var slot = Game.Locals.Slots[0];
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            // The others wait far off: a tower of friends to stand on is teamwork, not her own flight
            foreach (var other in Game.Roster.All.Where(f => f != Me))
                Place(other, Terrain.On(20 + 2 * (int)other.Fairy, -124) + Vector3.Up * 0.3f);
            float best = 0;
            foreach (float x in new[] { -30f, StairSide, 29f })
            {
                Place(Me, new Vector3(x, Mathf.Max(Terrain.Height(x, -146), Terrain.FarShelf + 0.8f) + 0.3f, -146));
                Game.Locals.Primary.SetLook(0, 0);
                await Wait(1.6);
                float floor = Me.GlobalPosition.Y;
                Input.ActionPress(InputSetup.MoveForward);
                for (int hop = 0; hop < 2; hop++)
                {
                    await Tap(InputSetup.Jump);
                    await Wait(0.05);
                    Input.ActionPress(InputSetup.Jump);
                    for (double t = 0; t < 2.5; t += 0.1)
                    {
                        await Wait(0.1);
                        best = Mathf.Max(best, Me.GlobalPosition.Y - floor);
                    }
                    Input.ActionRelease(InputSetup.Jump);
                    await Wait(0.8);
                }
                Input.ActionRelease(InputSetup.MoveForward);
            }
            Report($"{Me.Stats.DisplayName} alone stays under the cliff's edge (rose {best:0.0} m)", best < 5f);
            Game.Roster.SwapToNextBot(slot);
            await Wait(0.3);
        }
    }

    private const float StairSide = Cliff.StairX;

    private async Task TheCliff()
    {
        var stair = Get<Door>("CliffStair");
        var checkpoint = Get<Checkpoint>("CheckpointCliff");
        var spines = Get<ClingSurface>("CliffSpines");
        var branch = Get<GrowBranch>("CliffBranch");
        var thrown = Get<PressurePlate>("CliffPlateThrown");

        foreach (var (fairy, x) in new[] { (Heavy, 18f), (Game.Roster[FairyType.Small], 20f), (Game.Roster[FairyType.Swift], 24f) })
            Place(fairy, Terrain.On(x, -138) + Vector3.Up * 0.3f);
        Place(Me, Terrain.On(22, -138) + Vector3.Up * 0.3f);
        await Wait(1);
        Ask(thrown);
        double took = await Until(() => thrown.IsActive, 60);
        Report($"Jaru throws Sumare up to her plate ({took:0}s)", thrown.IsActive);
        Report("one plate does not raise the stair", !stair.Open);
        var stone = Game.Carry.Objects.First();
        var stoneHome = stone.GlobalPosition;
        stone.GlobalPosition = Cliff.FlownPlate + Vector3.Up;
        await Wait(1);
        Report("a stone thrown onto the other does not either", !stair.Open && stone.GlobalPosition.Y > PlateauY);
        stone.GlobalPosition = stoneHome;

        // Only Jaru: even from as high as she can cling, the edge is out of reach
        Ask(spines);
        await Until(() => Heavy.Clinging, 40);
        await Wait(3);
        Report("Jaru clings to the spiny wall", Heavy.Clinging);
        float bot = Heavy.GlobalPosition.Y;
        Heavy.GlobalPosition = Heavy.GlobalPosition with { Y = Terrain.FarShelf + 5.0f };
        Place(Me, Heavy.GlobalPosition + new Vector3(0, Heavy.BodyHeight + 0.4f, 0.3f));
        await Wait(1.8);
        await FlyTo(Cliff.FlownPlate, 4);
        Report("the plateau is out of reach from Jaru alone", Me.GlobalPosition.Y < PlateauY - 0.3f || !Me.IsOnFloor());
        Heavy.GlobalPosition = Heavy.GlobalPosition with { Y = bot };

        // Only Ipe: the branch is out of reach from the ground
        Ask(branch);
        await Until(() => branch.Solid, 30);
        var perch = branch.GlobalTransform * new Vector3(0, 0.15f, 1.5f);
        Place(Me, new Vector3(perch.X, Cliff.Mound.Y + 0.3f, perch.Z + 1.2f));
        await Wait(1.8);
        await FlyTo(perch, 4);
        Report("the branch is out of reach from the ground", Me.GlobalPosition.Y < perch.Y - 0.3f);

        // Both: mound, Jaru's head, branch, plateau
        Place(Me, new Vector3(Heavy.GlobalPosition.X, Cliff.Mound.Y + 0.3f, Heavy.GlobalPosition.Z + 1.9f));
        await Wait(1.8);
        await FlyTo(Heavy.GlobalPosition + new Vector3(0, Heavy.BodyHeight, 0.3f), 5);
        Report($"Irupe lands on Jaru's head (at {Me.GlobalPosition.Y - Terrain.FarShelf:0.0} m)", Me.IsOnFloor() && Me.GlobalPosition.Y > bot + 2);
        await Until(() => branch.Solid && Game.Roster[FairyType.Swift].Energy > 1.2f, 30);
        await Wait(1.8);
        await FlyTo(perch, 5);
        Report("then on Ipe's branch", Me.IsOnFloor() && Me.GlobalPosition.Y > perch.Y - 0.3f);
        await Wait(1.8);
        await FlyTo(Cliff.FlownPlate, 6);
        await Until(() => stair.Open, 3);
        Report("then on the plateau, and the stair rises", stair.Open);
        await Wait(4.5);

        Report("the stretch around the cliff heals", Get<HealingZone>("HealCliff").Healed);
        Report("the valley waits for its own puzzle", !Get<HealingZone>("HealValley").Healed);
        Place(Me, checkpoint.GlobalPosition + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("the cliff checkpoint counts", checkpoint.Activated);
        await FriendsUseTheStair();
    }

    /// <summary>The stair is on the bots' map: a friend asked up from the shelf walks (and hops) to the top.</summary>
    private async Task FriendsUseTheStair()
    {
        Place(Heavy, Terrain.On(Cliff.StairX, -124) + Vector3.Up * 0.3f);
        await Wait(1);
        bool Leads() => Game.Navigation.FindPath(Heavy.GlobalPosition, Terrain.On(Cliff.StairX, -162)) is { Length: > 1 } path && path[^1].Y > PlateauY - 1;
        // The map is baked again off the main thread, in real time: this run's clock may be much faster
        ulong start = Time.GetTicksMsec();
        while (!Leads() && Time.GetTicksMsec() - start < 20000) await Wait(0.5);
        Report("the bots' map leads up the stair", Leads());

        Place(Me, Terrain.On(Cliff.StairX, -162) + Vector3.Up * 0.3f);
        Game.Bots.Ask(Game.Locals.Slots[0].Id, (int)FairyType.Heavy, Me.GlobalPosition);
        double took = await Until(() => Heavy.GlobalPosition.Y > PlateauY - 0.5f, 30);
        Report($"a friend walks up the stair by herself ({took:0}s)", Heavy.GlobalPosition.Y > PlateauY - 0.5f);
    }

    private async Task TheGate()
    {
        var gate = Get<Door>("PalisadeGate");
        var rope = Get<PullRope>("PalisadeRope");
        var flower = Get<FlowerSwitch>("PalisadeFlower");
        var branch = Get<GrowBranch>("PalisadeBranch");
        var plate = Get<PressurePlate>("PalisadePlate");
        var checkpoint = Get<Checkpoint>("CheckpointGate");

        Place(Me, checkpoint.GlobalPosition + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("the gate's checkpoint waits for the gate", !checkpoint.Activated);

        int i = 0;
        foreach (var type in new[] { FairyType.Heavy, FairyType.Small, FairyType.Swift })
            Place(Game.Roster[type], new Vector3(Terrain.GateX - 3 + 3 * i++, PlateauY + 0.3f, Terrain.PalisadeZ + 14));
        var foot = Palisade.Tower + new Vector3(-5.6f, 0.3f, 0);
        Place(Me, foot);
        await Wait(1.8);
        await FlyTo(plate.GlobalPosition, 5);
        Report("the tower is out of reach from the ground", !plate.IsActive);

        // Jaru can throw her in there: that must not stand in for the climb
        var small = Game.Roster[FairyType.Small];
        var before = small.GlobalPosition;
        Place(small, plate.GlobalPosition + Vector3.Up * 0.3f);
        await Wait(0.4);
        Report("the tower's plate is too stiff for Sumare", !plate.IsActive && small.GlobalPosition.Y > plate.GlobalPosition.Y - 0.3f);
        Place(small, before);

        Ask(flower);
        double took = await Until(() => flower.On, 40);
        Report($"Sumare pollinates the caged flower ({took:0}s)", flower.On);
        Ask(rope);
        took = await Until(() => rope.IsActive, 40);
        Report($"Jaru hangs on the rope ({took:0}s)", rope.IsActive);
        Report("the gate waits for the plate", !gate.Open);

        Ask(branch);
        await Until(() => branch.Solid && Game.Roster[FairyType.Swift].Energy > 1.2f, 30);
        var perch = branch.GlobalTransform * new Vector3(0, 0.15f, 1.7f);
        Place(Me, foot);
        await Wait(1.8);
        await FlyTo(perch, 5);
        Report("Irupe lands on Ipe's branch", Me.IsOnFloor() && Me.GlobalPosition.Y > perch.Y - 0.3f);
        await Wait(1.8);
        await FlyTo(plate.GlobalPosition, 6);
        await Until(() => gate.Open, 5);
        Report("then on the plate, and the gate opens", gate.Open);
        await Wait(1.5);
        Report("the stretch behind the gate heals", Get<HealingZone>("HealGate").Healed);

        // Everyone lets go: it stays open, and the way on is walkable
        Place(Me, new Vector3(Terrain.GateX, PlateauY + 0.3f, Terrain.PalisadeZ + 4));
        Game.Locals.Primary.SetLook(0, 0);
        Input.ActionPress(InputSetup.MoveForward);
        await Wait(2.2);
        Input.ActionRelease(InputSetup.MoveForward);
        Report("the way through is open for good", gate.Open && Me.GlobalPosition.Z < Terrain.PalisadeZ - 3);
        Place(Me, checkpoint.GlobalPosition + Vector3.Up * 0.3f);
        await Wait(0.5);
        Report("the gate's checkpoint counts", checkpoint.Activated);
    }

    private void Ask(Node3D element)
    {
        var at = element is ClingSurface c ? c.GlobalPosition + Vector3.Up * c.Size.Y / 2 : element.GlobalPosition;
        Game.Bots.Ask(Game.Locals.Slots[0].Id, -1, at);
    }

    /// <summary>Takes off, rises above the target's height where she is, glides over it and drops. As a player would.</summary>
    private async Task FlyTo(Vector3 target, double seconds)
    {
        Vector3 To() => (target - Me.GlobalPosition) with { Y = 0 };
        void Look() => Game.Locals.Primary.SetLook(Mathf.Atan2(-To().X, -To().Z), 0);
        Look();
        await Tap(InputSetup.Jump);
        await Wait(0.1);
        Input.ActionPress(InputSetup.Jump);
        await Until(() => Me.GlobalPosition.Y > target.Y + 0.15f || Me.Energy < 1f, seconds, 0.02);
        Input.ActionPress(InputSetup.MoveForward);
        await Until(() => { Look(); return To().Length() < 0.35f; }, 2.5, 0.02);
        Input.ActionRelease(InputSetup.MoveForward);
        Input.ActionRelease(InputSetup.Jump);
        await Wait(0.8);
    }

    private async Task<double> Until(Func<bool> done, double seconds, double step = 0.1)
    {
        double t = 0;
        for (; t < seconds && !done(); t += step) await Wait(step);
        return t;
    }
}
