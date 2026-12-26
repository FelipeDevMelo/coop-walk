using System;
using System.Threading.Tasks;
using CoopWalk.UI;
using Godot;

namespace CoopWalk.Debugging;

/// <summary>
/// Photo booth for the lobby screen, with made-up players and no session. Saves user://lobby/*.png and quits:
///   godot --path . --resolution 1600x900 res://Scripts/Debugging/LobbyBooth.tscn -- [--lang=pt_BR] [--animation]
/// With --animation it films fairies being chosen one after another instead (user://lobby/anim/, 20 fps).
/// </summary>
public partial class LobbyBooth : Node
{
    private static readonly LobbyPlayer Ana = new(1, "Ana", FairyType.Heavy, false), Bia = new(2, "Bia", FairyType.Swift, false),
        Caio = new(3, "Caio", FairyType.Swift, false), Davi = new(4, "Davi", FairyType.Small, false);

    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        if (Array.Find(args, a => a.StartsWith("--lang=")) is { } lang)
        {
            Loc.Apply(); // loads the translations
            TranslationServer.SetLocale(lang["--lang=".Length..]);
        }
        var view = new LobbyView();
        AddChild(view);
        await Frame();
        DirAccess.MakeDirRecursiveAbsolute("user://lobby/anim");
        if (Array.IndexOf(args, "--animation") >= 0) await Film(view);
        else
        {
            await Still(view, "1-arriving", null, Ana);
            await Still(view, "2-choosing", null, Ana with { Ready = true }, Bia, Caio, Davi);
            await Still(view, "3-everyone", 3, Ana with { Ready = true }, Bia with { Ready = true },
                Caio with { Ready = true, Fairy = FairyType.Lantern }, Davi with { Ready = true });
            await Still(view, "4-two-players", 3, Ana with { Ready = true }, Bia with { Ready = true, Fairy = FairyType.Lantern });
        }
        GD.Print("Lobby booth: saved to ", ProjectSettings.GlobalizePath("user://lobby"));
        GetTree().Quit();
    }

    private static string Help => Loc.T("Left / Right: look    Enter / A: choose    Esc / B: back");
    private static string Side(LobbyPlayer[] players) => Loc.T("{0} of {1} players", players.Length, 4);

    private async Task Still(LobbyView view, string name, int? countdown, params LobbyPlayer[] players)
    {
        view.Show(players, countdown, Help, Side(players), atOnce: true);
        for (int i = 0; i < 70; i++) view.Stage.Advance(1f / 60);
        for (int i = 0; i < 8; i++) await Frame();
        Save(name);
    }

    private async Task Film(LobbyView view)
    {
        var steps = new (float Seconds, int? Countdown, LobbyPlayer[] Players)[]
        {
            (0.8f, null, new[] { Ana, Bia }),
            (1.0f, null, new[] { Ana with { Ready = true }, Bia, Caio }),
            (0.9f, null, new[] { Ana with { Ready = true }, Bia, Caio, Davi }),
            (0.9f, null, new[] { Ana with { Ready = true }, Bia with { Ready = true }, Caio, Davi }),
            (0.6f, null, new[] { Ana with { Ready = true }, Bia with { Ready = true }, Caio with { Fairy = FairyType.Lantern }, Davi }),
            (0.9f, null, new[] { Ana with { Ready = true }, Bia with { Ready = true }, Caio with { Fairy = FairyType.Lantern }, Davi with { Ready = true } }),
            (1.0f, 3, new[] { Ana with { Ready = true }, Bia with { Ready = true }, Caio with { Fairy = FairyType.Lantern, Ready = true }, Davi with { Ready = true } }),
            (1.0f, 2, new[] { Ana with { Ready = true }, Bia with { Ready = true }, Caio with { Fairy = FairyType.Lantern, Ready = true }, Davi with { Ready = true } }),
        };
        int n = 0;
        foreach (var (seconds, countdown, players) in steps)
        {
            view.Show(players, countdown, Help, Side(players));
            for (float t = 0; t < seconds; t += 0.05f)
            {
                view.Stage.Advance(0.05f);
                await Frame();
                Save($"anim/f{n++:0000}");
            }
        }
    }

    private async Task Frame() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

    private void Save(string name) => GetViewport().GetTexture().GetImage().SavePng($"user://lobby/{name}.png");
}
