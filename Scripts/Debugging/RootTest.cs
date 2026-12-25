using Godot;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--root-test" (forest, hosting as Heavy): the hall under the Mother Tree. The ground holds until the fourth
/// seed, everybody walks down and back up, and the water runs only when each fairy has done her part.
/// </summary>
public partial class RootTest : LevelOneTest
{
    protected override string Label => "Root test";
    protected override bool CanStart => Game.Levels.CurrentId == "forest" && Game.Locals.Primary.Target?.Fairy == FairyType.Heavy;

    private static readonly Vector3 Lid = new(0, 0.3f, 22.6f);
    private static readonly string[] Stones = { "RootStoneA", "RootStoneB", "RootStoneC" };
    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    protected override async Task Run()
    {
        await Wait(1.5);
        await TheGround();
        await DownAndUp();
        await TheBots();
        await TheStones();
        await TheSource();
        GetTree().Quit();
    }

    private async Task TheGround()
    {
        var lid = Get<Door>("RootLid");
        Aside();
        Place(Me, new Vector3(0, 0.3f, 18.8f));
        await Wait(0.3);
        bool level = await Walk(5, new Vector2(1, 21), new Vector2(-1, 24), new Vector2(0, 26)) && Me.GlobalPosition.Y > -0.1f;
        Report("at first the ground there is like any other", level && !lid.Open);
        bool held = true;
        foreach (var bed in new[] { "CaveSeedBed", "LajedoSeedBed", "SpringSeedBed" })
        {
            Get<SeedBed>(bed).Planted = true;
            await Wait(0.4);
            held &= !lid.Open;
        }
        Place(Me, Lid);
        await Wait(0.5);
        held &= Me.IsOnFloor() && Me.GlobalPosition.Y > -0.1f;
        Get<SeedBed>("FallenSeedBed").Planted = true;
        await Wait(2);
        Report("the fourth seed opens it, not the third", held && lid.Open && Me.GlobalPosition.Y < -0.5f);
        Report("and whoever stood on it lands on the way down", Me.IsOnFloor() && Me.GlobalPosition.Y > -4);
    }

    private async Task DownAndUp()
    {
        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            Aside();
            Place(Me, new Vector3(0, 0.3f, 18.8f));
            await Wait(0.4);
            bool down = await Walk(14, new(0, 24), new(0, 30), new(0, 36), Flat(RootHall.Middle)) && Me.GlobalPosition.Y < RootHall.Floor + 0.3f;
            bool up = await Walk(14, new(0, 36), new(0, 30), new(0, 24), new(0, 18.8f)) && Me.GlobalPosition.Y > -0.1f;
            Report($"{Me.Stats.DisplayName} walks down and back up", down && up);
            Game.Roster.SwapToNextBot(Game.Locals.Slots[0]);
            await Wait(0.2);
        }
    }

    private async Task TheBots()
    {
        await Become(FairyType.Lantern);
        Place(Me, new Vector3(0, 0.3f, 18.8f));
        foreach (var fairy in Game.Roster.All)
        {
            if (fairy != Me) Place(fairy, new Vector3(-3 + 2 * (int)fairy.Fairy, 0.3f, 16.5f));
        }
        await Tap(InputSetup.BotsFollowAll);
        await Wait(0.5);
        await Walk(14, new(0, 24), new(0, 30), new(0, 36), Flat(RootHall.Middle));
        bool Near() => Game.Roster.All.All(f => f.GlobalPosition.DistanceTo(Me.GlobalPosition) < 9);
        await Until(Near, 15);
        Report("the bots follow her down", Near());
        await Tap(InputSetup.BotsWaitAll);
        if (!Near()) GD.Print($"{Label}: at {string.Join(" ", Game.Roster.All.Select(f => $"{f.Stats.DisplayName} {f.GlobalPosition}"))}");

        var stone = Get<TurningStone>("RootStoneB");
        Game.Bots.Ask(1, -1, Get<PullRope>("RootStoneBRope").GlobalPosition);
        await Until(() => stone.IsActive && !Game.Roster[FairyType.Heavy].Hanging, 25);
        await Wait(1);
        Report("asked for help, a bot Jaru turns a stone and lets go in time", stone.IsActive);
        stone.Kept = 0;
    }

    private async Task TheStones()
    {
        var curtain = Get<Door>("RootCurtain");
        await Become(FairyType.Lantern);
        Aside();
        Place(Me, RootHall.At(0, 3, 0.3f));
        await Wait(0.5);
        bool dark = Stones.All(s => !Get<LightClue>(s + "Clue").Lit);
        bool lit = true;
        foreach (var stone in Stones)
        {
            Place(Me, Get<PullRope>(stone + "Rope").GlobalPosition.Lerp(RootHall.Middle, 0.3f) + Vector3.Up * 0.3f);
            await Wait(0.3);
            Input.ActionPress(InputSetup.Magic);
            await Wait(0.5);
            lit &= Get<LightClue>(stone + "Clue").Lit;
            Input.ActionRelease(InputSetup.Magic);
            await Wait(0.3);
        }
        Report("only Irupe's light tells what each stone must show", dark && lit);

        var rope = Get<PullRope>("RootStoneARope");
        var first = Get<TurningStone>("RootStoneA");
        Place(Me, rope.GlobalPosition + Vector3.Up * 0.2f);
        await Wait(0.3);
        Input.ActionPress(InputSetup.Grab);
        await Wait(2.5);
        Input.ActionRelease(InputSetup.Grab);
        bool light = first.Side == 0 && rope.Pull < 0.05f;
        await Become(FairyType.Heavy);
        bool each = true;
        foreach (var name in Stones)
        {
            each &= !curtain.Open;
            var stone = Get<TurningStone>(name);
            Aside();
            Place(Me, RootHall.Middle + Vector3.Up * 0.3f);
            await Wait(0.3);
            each &= await Walk(6, Flat(Get<PullRope>(name + "Rope").GlobalPosition));
            Input.ActionPress(InputSetup.Magic);
            await Until(() => stone.Right, 12, 0.02);
            Input.ActionRelease(InputSetup.Magic);
            await Wait(1.5);
            each &= stone.IsActive;
        }
        Report("only Jaru's weight turns them, and each stops where she lets go", light && each);
        Report("the three together open the crack", curtain.Open);
    }

    private async Task TheSource()
    {
        var flower = Get<FlowerSwitch>("RootFlower");
        var water = Get<Door>("RootWater");
        var plate = Get<PressurePlate>("RootPlate");
        var seed = Get<GrowPlant>("RootSeed");
        async Task In()
        {
            Aside();
            Place(Me, RootHall.Den + new Vector3(4, 0.3f, 0));
            await Wait(0.4);
            await Walk(2.5, Flat(RootHall.Den) + new Vector2(0.4f, 0));
        }
        await Become(FairyType.Lantern);
        await In();
        bool tooBig = Me.GlobalPosition.X > RootHall.Den.X + 1.3f;
        await Become(FairyType.Small);
        await In();
        Report("only Sumare gets in to the source", tooBig && flower.On);
        Report("she gets out again", await Walk(3, Flat(RootHall.Den) + new Vector2(4, 0)));

        // Straight up, and from Jaru's head
        await Become(FairyType.Lantern);
        bool cheat = false;
        void Look() => cheat |= plate.IsActive || Me.GlobalPosition.Y > plate.GlobalPosition.Y - 0.1f;
        foreach (float up in new[] { 0f, 2.4f })
        {
            Aside();
            var foot = RootHall.At(125, 3.6f, 0.2f);
            if (up > 0) Place(Game.Roster[FairyType.Heavy], foot);
            await Wait(0.3);
            Place(Me, foot + Vector3.Up * up);
            await Wait(1.8);
            await Fly(plate.GlobalPosition, 3, Look);
        }
        Report("nobody flies up to the ledge", !cheat && !water.Open);
        if (cheat) GD.Print($"{Label}: flew to {Me.GlobalPosition}, plate at {plate.GlobalPosition}");

        // Ipe grows the seed under her
        Aside();
        Place(Me, seed.GlobalPosition + Vector3.Up * 0.8f);
        await Become(FairyType.Swift);
        Place(Me, RootHall.At(30, 2.5f, 0.3f));
        var to = seed.GlobalPosition - Me.GlobalPosition;
        await Wait(0.8);
        Input.ActionPress(InputSetup.Magic);
        for (float pitch = -0.9f; pitch < 0.3f && seed.Height < 0.6f; pitch += 0.1f)
        {
            Game.Locals.Primary.SetLook(Mathf.Atan2(-to.X, -to.Z), pitch);
            await Wait(0.35);
        }
        await Until(() => seed.Height > seed.MaxHeight - 0.05f, 6);
        bool grown = seed.Height > seed.MaxHeight - 0.05f;
        await Become(FairyType.Lantern);
        Input.ActionRelease(InputSetup.Magic);
        await FlyTo(plate.GlobalPosition + Vector3.Up * 0.2f, 3);
        await Wait(0.5);
        Report("Ipe's plant takes a friend there, and the water runs", grown && Me.IsOnFloor() && water.Open);
        if (!water.Open) GD.Print($"{Label}: seed {seed.Height} me {Me.GlobalPosition} plate {plate.GlobalPosition}");
        await Walk(3, Flat(RootHall.Middle));
        await Wait(1.5);
        Report("for good", water.Open && water.Latched && !plate.IsActive && Me.GlobalPosition.Y < RootHall.Floor + 0.4f);
    }

    /// <summary>Everybody but the player waits far off in the hub.</summary>
    private void Aside()
    {
        foreach (var fairy in Game.Roster.All)
        {
            fairy.FollowTarget = null;
            if (fairy != Me) Place(fairy, new Vector3(-3 + 2 * (int)fairy.Fairy, 0.3f, 48));
        }
    }
}
