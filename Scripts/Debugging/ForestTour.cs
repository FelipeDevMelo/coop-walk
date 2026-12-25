using Godot;
using System.Threading.Tasks;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Debugging;

/// <summary>
/// "--forest-tour=&lt;folder&gt;" (forest, hosting, windowed): puts the player's fairy at the main places of
/// the hub and Level 1 in turn, looking along the trail, and saves a screenshot of each: how the world looks
/// to a player, without anyone playing. Pass --fairy to choose who stands there.
/// </summary>
public partial class ForestTour : TestScenario
{
    private readonly string _folder;

    public ForestTour(string folder) => _folder = folder;

    protected override string Label => "Forest tour";
    protected override bool CanStart => Game.Levels.CurrentId == "forest" && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var me = Game.Locals.Primary.Target;
        var rig = Game.Locals.Primary;
        DirAccess.MakeDirRecursiveAbsolute(_folder);
        await Wait(2);

        // name, point of Level 1's trail (z), sideways shift, camera yaw (0 looks north, along the trail)
        var stops = new (string Name, float Z, float Yaw)[]
        {
            ("overlook", 4f, 0f), ("valley-pond", -72f, 0f), ("canyon-edge", -97f, 0f),
            ("far-shelf", -122f, 0f), ("palisade", -195f, 0f), ("colossus-foot", -232f, 0f),
        };
        int n = 0;
        Place(me, new Vector3(0, 0.2f, 44));
        rig.SetLook(0, -0.2f);
        await Wait(2.5);
        Shot(n++, "hub-spawn");
        // The hub's carvings, from where a player reads them
        var carvings = new (string Name, Vector3 At, float Yaw, float Pitch)[]
        {
            ("swap", new(1.8f, 0.2f, 44), 0.2f, -0.55f), ("sprout", new(1.5f, 0.2f, 41), 0.15f, 0f),
            ("rope", new(9.8f, 0.2f, 43), 0f, -0.5f), ("throw", new(-10.2f, 0.2f, 39.5f), 0.2f, -0.55f),
            ("gather", new(1.8f, 0.2f, 24.6f), 0.2f, -0.55f), ("gate", new(0, 0.2f, 17), 0f, 0f),
        };
        foreach (var (name, at, yaw, pitch) in carvings)
        {
            Place(me, at);
            rig.SetLook(yaw, pitch);
            await Wait(2.5);
            Shot(n++, $"hub-{name}");
        }
        foreach (var (name, z, yaw) in stops)
        {
            var at = Terrain.On(Terrain.PathX(z), z) + new Vector3(0, -MandacaruLevel.HubDrop + 0.4f, 0);
            Place(me, at);
            rig.SetLook(yaw, -0.2f);
            await Wait(2.5);
            Shot(n++, name);
        }
        GetTree().Quit();
    }

    private void Shot(int index, string name)
    {
        var image = GetViewport().GetTexture().GetImage();
        string path = $"{_folder}/{index:00}-{name}.png";
        image.SavePng(path);
        GD.Print($"{Label}: saved {path}");
    }
}
