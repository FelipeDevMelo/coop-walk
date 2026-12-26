using CoopWalk.UI;
using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>"--menu-pointer-test": mouse and keyboard take turns on the main menu, and only one line is ever marked.</summary>
public partial class MenuPointerTest : TestScenario
{
    private SubViewport _screen;
    private MainMenu _menu;

    protected override string Label => "Menu pointer test";
    protected override bool CanStart => Game.Menu.IsOpen;

    protected override async Task Run()
    {
        // The engine only tracks hovering in a window the real mouse is over, so the test uses a menu of its own
        // in a viewport it can put a mouse into
        _screen = new SubViewport { Size = new Vector2I(1280, 720) };
        AddChild(_screen);
        _menu = new MainMenu { Game = Game };
        _screen.AddChild(_menu);
        _screen.AddChild(new MenuPointer());
        await Wait(1);
        _screen.Notification((int)NotificationVpMouseEnter);
        await MoveTo("Controls");
        Report("the mouse takes the focus", Marked() == "Controls");
        await Press(Key.Down);
        Report("a key moves on and leaves the mouse's line unmarked", Marked() == "Settings");
        await MoveTo("Quit");
        Report("the mouse takes the focus back", Marked() == "Quit");
        await MoveTo("Host online game");
        await Click("Host online game");
        Report("a click opens the page", Find("Host on LAN / direct IP") != null);
        await Press(Key.Escape);
        Report("going back by key marks one line", Marked() == "Host online game");
        await MoveTo("Host online game");
        await Click("Host online game");
        Find("Back").EmitSignal(BaseButton.SignalName.Pressed); // home opens again under a mouse at rest
        await Wait(0.3);
        Report("a page opening under the mouse marks one line", !Marked().Contains(','));
        await MoveTo("Join online game");
        await Click("Join online game");
        var address = _menu.FindChildren("*", "LineEdit", owned: false).Cast<LineEdit>().First(e => e.IsVisibleInTree());
        address.GrabFocus();
        await MoveTo("Join by IP");
        Report("the mouse leaves a text field its focus", address.HasFocus());
        GetTree().Quit();
    }

    /// <summary>Every button that looks chosen: under the mouse or with a visible focus.</summary>
    private string Marked() => string.Join(",", Buttons().Where(b => b.IsHovered() || b.HasFocus(true)).Select(b => b.Text));

    private IEnumerable<Button> Buttons() =>
        _menu.FindChildren("*", "Button", owned: false).Cast<Button>().Where(b => b.IsVisibleInTree());

    private Button Find(string text) => Buttons().FirstOrDefault(b => b.Text == text);

    private async Task MoveTo(string text)
    {
        var at = Find(text).GetGlobalRect().GetCenter();
        _screen.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = Vector2.One }, inLocalCoords: true);
        await Wait(0.2);
    }

    private async Task Click(string text)
    {
        var at = Find(text).GetGlobalRect().GetCenter();
        foreach (bool down in new[] { true, false })
        {
            _screen.PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down }, inLocalCoords: true);
            await Wait(0.1);
        }
        await Wait(0.2);
    }

    private async Task Press(Key key)
    {
        foreach (bool down in new[] { true, false })
            _screen.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        await Wait(0.3);
    }
}
