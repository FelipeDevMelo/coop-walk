using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--camera-test" (mandacaru or forest, hosting): in every closed room, looking all around from its middle and
/// from beside its walls, nothing solid ever comes between a fairy's head and the player's eye. Each picture is
/// checked as it is drawn, turning fast, so a camera that is a frame late counts too.
/// </summary>
public partial class CameraTest : LevelOneTest
{
    protected override string Label => "Camera test";
    protected override bool CanStart => Game.Levels.CurrentId is "mandacaru" or "forest" && Me != null;

    private const float NearPlane = 0.1f; // a wall this close to the eye would be cut open

    /// <summary>A room: where one stands in it, how far the walls are to each side, and whether only Sumare fits.</summary>
    private record Room(string Name, Vector3 At, float X, float Z, bool Den = false);

    private static Room[] Level1 => new Room[]
    {
        new("the painted cave", PaintedCave.Middle, 4.2f, 4.2f),
        new("the cave's upper room", PaintedCave.Middle + new Vector3(0, 7.8f, 5f), 3f, 1f),
        new("the fallen cactus", FallenCactus.At(0, -205), 1.5f, 10f),
        new("the fallen cactus' arm", FallenCactus.Burrow, 0.8f, 0.8f, true),
    };

    private static Room[] Hub => new Room[]
    {
        new("the nook", new Vector3(16, 0, 40), 0.9f, 1.1f),
        new("the way down to the root hall", new Vector3(0, -8.5f, 31.5f), 1.2f, 0),
        new("the root hall", RootHall.Middle, 7.5f, 7.5f),
        new("the root hall's crack", RootHall.Den, 0.8f, 0.8f, true),
    };

    /// <summary>Runs once everything else has moved this frame.</summary>
    private partial class Late : Node
    {
        public Action Each;
        public override void _Process(double delta) => Each?.Invoke();
    }

    protected override async Task Run()
    {
        await Wait(1.5);
        var late = new Late { ProcessPriority = 1000 };
        AddChild(late);
        foreach (var room in Game.Levels.CurrentId == "forest" ? Hub : Level1)
        {
            int looks = 0, bad = 0;
            string worst = "";
            foreach (var fairy in room.Den ? new[] { FairyType.Small } : new[] { FairyType.Heavy, FairyType.Small, FairyType.Lantern })
            {
                await Become(fairy);
                foreach (var other in Game.Roster.All)
                    if (other != Me) Place(other, Game.Levels.Current.SpawnPoint + new Vector3((int)other.Fairy * 2, 0.3f, 0));
                foreach (var (x, z) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    Place(Me, room.At + new Vector3(x * room.X, 0.2f, z * room.Z));
                    await Wait(0.5);
                    foreach (var (yaw, pitch, eye, what) in await LookAround(late))
                    {
                        looks++;
                        if (what == null) continue;
                        bad++;
                        worst = $"{fairy} at {Me.GlobalPosition - room.At} yaw {yaw:0.0} pitch {pitch:0.0}: eye {eye - room.At} behind {what}";
                    }
                }
            }
            Report($"in {room.Name} the camera stays inside", bad == 0);
            if (bad > 0) GD.Print($"{Label}: {bad} of {looks} looks, e.g. {worst}");
        }
        GetTree().Quit();
    }

    private async Task<List<(float, float, Vector3, string)>> LookAround(Late late)
    {
        var rig = Game.Locals.Primary;
        var seen = new List<(float, float, Vector3, string)>();
        int step = -1;
        const int yaws = 18;
        var pitches = new[] { -1.2f, -0.8f, -0.35f, 0f, 0.5f };
        late.Each = () =>
        {
            if (step >= 0) seen.Add((rig.Yaw, rig.Pitch, rig.Eye, Between(rig.Eye)));
            step++;
            if (step == yaws * pitches.Length) late.Each = null;
            else rig.SetLook(Mathf.Tau * step / yaws, pitches[step / yaws]);
        };
        await Until(() => late.Each == null, 30, 0.02);
        return seen;
    }

    /// <summary>What solid thing is between the fairy's head and the eye, or around the eye.</summary>
    private string Between(Vector3 eye)
    {
        var space = Me.GetWorld3D().DirectSpaceState;
        var self = new Godot.Collections.Array<Rid> { Me.GetRid() };
        // Inside a wall or behind it: straight lines there are cut, from either side
        using var ray = PhysicsRayQueryParameters3D.Create(Me.GlobalPosition + Vector3.Up * 1.4f * Me.Stats.Scale, eye);
        ray.Exclude = self;
        using var hit = space.IntersectRay(ray);
        if (hit.Count > 0) return ((Node)hit["collider"].AsGodotObject()).Name;
        using var ball = new SphereShape3D { Radius = NearPlane };
        using var around = new PhysicsShapeQueryParameters3D { Shape = ball, Transform = new Transform3D(Basis.Identity, eye), Exclude = self };
        var touching = space.IntersectShape(around, 1);
        return touching.Count > 0 ? ((Node)touching[0]["collider"].AsGodotObject()).Name + " (touching)" : null;
    }
}
