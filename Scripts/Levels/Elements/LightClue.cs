using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A painting, number or symbol on a wall that shows only under the Lantern fairy's light.
/// Every peer decides from her replicated state, so nothing here is synced.
/// </summary>
public partial class LightClue : Node3D
{
    [Export] public string Text { get; set; } = "?";

    /// <summary>A painting (a <see cref="RockArt"/> name) in place of the text, this wide in metres.</summary>
    [Export] public string Painting { get; set; } = "";
    [Export] public float Width { get; set; } = 2f;

    private Node3D _label;

    public bool Lit => _label != null && _label.Visible;

    public override void _Ready()
    {
        if (Painting != "")
        {
            _label = RockArt.Paint(this, Painting, Vector3.Zero, 0, Width, RockArt.Glowing);
            _label.Visible = false;
            return;
        }
        _label = new Label3D
        {
            Text = Text,
            FontSize = 160,
            PixelSize = 0.01f,
            Modulate = new Color(0.65f, 0.95f, 1f),
            OutlineSize = 12,
            Visible = false,
        };
        AddChild(_label);
    }

    public void SetLit(bool lit)
    {
        if (lit == _label.Visible) return;
        _label.Visible = lit;
        if (lit) GD.Print($"{Name} shows");
    }
}
