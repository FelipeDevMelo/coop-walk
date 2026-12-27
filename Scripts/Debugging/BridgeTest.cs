using Godot;
using System.Linq;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--bridge-test" (mandacaru level, hosting as Heavy): the valley's rope bridge. It hangs in sight and lies over
/// the ground at both ends, gives way under weight and comes back, and every fairy walks it without a jump.
/// </summary>
public partial class BridgeTest : LevelOneTest
{
    protected override string Label => "Bridge test";
    protected override bool CanStart => Game.Levels.CurrentId == "mandacaru" && Game.Locals.Primary.Target?.Fairy == FairyType.Heavy;

    private SwingBridge _bridge;

    protected override async Task Run()
    {
        _bridge = Get<SwingBridge>("Bridge");
        await Wait(1.5);
        var eye = _bridge.RestEnd - _bridge.GlobalBasis.Z * 0.4f + Vector3.Up * 2.5f; // at the edge
        Report("hanging, its knot is in sight and in the tongue's reach", !Blocked(eye, _bridge.GrabPoint) && eye.DistanceTo(_bridge.GrabPoint) < TongueTarget.Range - 3);
        int buried = 0;
        for (int i = 0; i < 24; i++) // it swings in the wind
        {
            buried += Buried(0.02f);
            await Wait(0.5);
        }
        Report("hanging, no part of it is in the rock", buried == 0);

        // Hauled up as the host does it, then let go halfway and hauled again
        await Haul(0.4f);
        float held = _bridge.DeckAt(1).Y;
        _bridge.Drop = 1;
        await Wait(1);
        float falling = _bridge.DeckAt(1).Y;
        await Wait(3.5);
        GD.Print($"{Label}: the loose end fell from {held:0.0} to {falling:0.0}, and hangs at {_bridge.DeckAt(1).Y:0.0}");
        Report("let go, it falls loose", falling < held - 1.5f && _bridge.DeckAt(1).Y < held - 5);
        await Haul(0f);
        await Wait(2);
        _bridge.Locked = true;
        GD.Print($"{Label}: ends {_bridge.DeckAt(0)} and {_bridge.DeckAt(1)}, steepest {Steepest():0} degrees");
        Report("across, no part of it is under the ground", Buried(0.05f) == 0);

        float rest = _bridge.DeckAt(0.5f).Y;
        Place(Me, _bridge.DeckAt(0.5f) + Vector3.Up * 3);
        float lowest = rest;
        for (int i = 0; i < 30; i++)
        {
            await Wait(0.05);
            lowest = Mathf.Min(lowest, _bridge.DeckAt(0.5f).Y);
        }
        await Wait(1.5);
        float under = _bridge.DeckAt(0.5f).Y;
        GD.Print($"{Label}: the middle dips {rest - lowest:0.00} m as Jaru lands and {rest - under:0.00} m under her");
        Report("it dips under Jaru, more as she lands", rest - under > 0.2f && lowest < under - 0.03f && Me.IsOnFloor());
        Place(Me, _bridge.TongueSpot + Vector3.Up * 0.5f);
        await Wait(4);
        Report("and comes back up without her", Mathf.Abs(_bridge.DeckAt(0.5f).Y - rest) < 0.12f);

        foreach (var fairy in new[] { FairyType.Heavy, FairyType.Small, FairyType.Swift, FairyType.Lantern })
        {
            await Become(fairy);
            foreach (var other in Game.Roster.All.Where(f => f != Me)) Place(other, Terrain.OnPath(-80 + (int)other.Fairy * 2) + Vector3.Up * 0.3f);
            Place(Me, _bridge.TongueSpot + Vector3.Up * 0.3f);
            await Wait(0.6);
            Report($"{fairy} walks up it", await Cross(-1) && Me.GlobalPosition.Y > _bridge.GlobalPosition.Y - 0.5f);
            Report($"{fairy} walks down it", await Cross(1) && Mathf.Abs(Me.GlobalPosition.Y - _bridge.RestEnd.Y) < 1.5f);
        }

        // All four in the middle: still across, still carrying them
        foreach (var fairy in Game.Roster.All) Place(fairy, _bridge.DeckAt(0.4f + 0.07f * (int)fairy.Fairy) + Vector3.Up * 0.6f);
        await Wait(2.5);
        GD.Print($"{Label}: with all four the middle is {rest - _bridge.DeckAt(0.5f).Y:0.00} m down, steepest {Steepest():0} degrees");
        Report("it carries all four", Game.Roster.All.All(f => f.IsOnFloor() && f.GlobalPosition.DistanceTo(_bridge.DeckAt(0.5f)) < 6));
        GetTree().Quit();
    }

    private async Task Haul(float to)
    {
        while (_bridge.Drop > to + 0.001f)
        {
            _bridge.Drop = Mathf.MoveToward(_bridge.Drop, to, 0.02f);
            _bridge.Locked = true; // the host's own step would let it fall
            await Wait(0.03);
        }
        await Wait(0.3);
    }

    private Task<bool> Cross(int way)
    {
        var (near, far) = (_bridge.TongueSpot, _bridge.GlobalPosition - _bridge.GlobalBasis.Z * 3);
        var to = way < 0 ? far : near;
        float steps = 6;
        var points = Enumerable.Range(1, (int)steps).Select(i => (way < 0 ? near : far).Lerp(to, i / steps)).Select(p => new Vector2(p.X, p.Z));
        return Walk(12, points.ToArray());
    }

    /// <summary>How many places of the deck, over its middle and both edges, are in the ground.</summary>
    private int Buried(float allowed)
    {
        int buried = 0;
        for (float s = 0; s <= 1; s += 0.01f)
            foreach (float side in new[] { -1.9f, 0f, 1.9f })
            {
                var at = _bridge.DeckAt(s) + _bridge.GlobalBasis.X * side;
                if (Ground(at) is not { } ground || ground < at.Y + allowed) continue;
                buried++;
                GD.Print($"{Label}: {s:0.00} of the way, {side} m aside: deck at {at.Y:0.00}, ground at {ground:0.00}");
            }
        return buried;
    }

    private float? Ground(Vector3 at)
    {
        using var query = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 40, at + Vector3.Down * 60);
        query.CollisionMask = Bots.BotNavigation.BakedBodyLayer;
        var hit = Me.GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count > 0 ? hit["position"].AsVector3().Y : null;
    }

    private bool Blocked(Vector3 from, Vector3 to)
    {
        using var query = PhysicsRayQueryParameters3D.Create(from, to);
        query.CollisionMask = Bots.BotNavigation.BakedBodyLayer;
        return Me.GetWorld3D().DirectSpaceState.IntersectRay(query).Count > 0;
    }

    private float Steepest()
    {
        float most = 0;
        for (float s = 0; s < 0.95f; s += 0.05f)
        {
            var along = _bridge.DeckAt(s + 0.05f) - _bridge.DeckAt(s);
            most = Mathf.Max(most, Mathf.RadToDeg(Mathf.Atan2(Mathf.Abs(along.Y), new Vector2(along.X, along.Z).Length())));
        }
        return most;
    }
}
