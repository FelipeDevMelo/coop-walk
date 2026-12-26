using Godot;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--ui-tour=&lt;folder&gt;" (windowed): presses its way through every page of the main menu, or of the pause menu
/// when a session starts too (--host or --split), and saves a screenshot of each: how the interface looks,
/// without anyone clicking.
/// </summary>
public partial class UiTour : TestScenario
{
    private readonly string _folder;
    private int _shots;

    public UiTour(string folder) => _folder = folder;

    protected override string Label => "UI tour";
    protected override bool CanStart => Game.Menu.IsOpen || Game.Levels.Current != null;

    protected override async Task Run()
    {
        DirAccess.MakeDirRecursiveAbsolute(_folder);
        bool inGame = !Game.Menu.IsOpen;
        await Wait(1.5);
        if (inGame)
        {
            await Shot("hud");
            await Wait(11); // until everything that fades is gone
            await Shot("hud at rest");
            Game.Pause.Open();
        }
        await Shot("home");

        Node menu = inGame ? Game.Pause : Game.Menu;
        foreach (var page in inGame ? new[] { "Players on this PC", "Controls" } : new[] { "Local co-op", "Host online game", "Join online game", "Controls" })
        {
            Press(menu, page);
            await Shot(page);
            Press(menu, "Back");
        }
        Press(menu, "Settings");
        foreach (var tab in new[] { "Video", "Audio", "Camera", "Controls", "Game" })
        {
            Press(menu, tab);
            await Shot($"Settings {tab}");
        }
        Press(menu, "Back");
        if (inGame)
        {
            Press(menu, "Leave to main menu");
            await Shot("Leave");
        }
        GetTree().Quit();
    }

    private void Press(Node menu, string text)
    {
        var button = menu.FindChildren("*", "Button", owned: false).Cast<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == text);
        if (button == null) GD.Print($"{Label}: FAILED to find the button \"{text}\"");
        else button.EmitSignal(BaseButton.SignalName.Pressed);
    }

    private async Task Shot(string name)
    {
        await Wait(0.3);
        string path = $"{_folder}/{_shots++:00}-{name.ToLowerInvariant().Replace(' ', '-')}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"{Label}: saved {path}");
    }
}
