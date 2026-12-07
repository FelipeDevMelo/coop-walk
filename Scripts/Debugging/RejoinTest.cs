using System.Linq;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--rejoin-test" (joining): after the connection is lost, presses Rejoin and waits for the outcome,
/// which is the level again when a host is back, or the main menu with a message when none is.
/// </summary>
public partial class RejoinTest : TestScenario
{
    protected override string Label => "Rejoin test";
    protected override bool CanStart => LostSession.Target != null; // set only by a lost connection

    protected override async Task Run()
    {
        await Wait(1);
        bool buttonShown = Game.Menu.FindChildren("*", "Button", true, false).OfType<RejoinButton>().Any(b => b.IsVisibleInTree());
        Report("offered after the disconnect", Game.Menu.IsOpen && Game.Levels.Current == null && buttonShown);
        Game.Session.Rejoin();
        // Longer than the join timeout
        for (int i = 0; i < 30 && !Game.Menu.IsOpen && Game.Levels.Current == null; i++) await Wait(0.5);
        if (Game.Levels.Current != null) Report("rejoined the game", true);
        else Report("failed rejoin returns to the menu", Game.Menu.IsOpen && LostSession.Target != null);
    }
}
