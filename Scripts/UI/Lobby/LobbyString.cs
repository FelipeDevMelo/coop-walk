using System.Linq;
using Godot;

namespace CoopWalk.UI;

/// <summary>The string the lobby's booklets hang from, sagging a little across the whole screen.</summary>
public partial class LobbyString : Control
{
    /// <summary>How far down the string is at x, in the lobby's 1600 units.</summary>
    public static float Sag(float x) => 26 * (1 - Mathf.Pow(x / 800 - 1, 2));

    public override void _Draw()
    {
        var points = Enumerable.Range(-20, 81).Select(i => new Vector2(i * 40, Sag(i * 40))).ToArray();
        DrawPolyline(points, UiTheme.Ink, 8, true);
        DrawPolyline(points, UiTheme.Paper, 3.5f, true);
    }
}
