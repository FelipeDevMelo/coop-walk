using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A painting, number or symbol on a wall that shows only under the Lantern fairy's light.
/// Every peer decides from her replicated state, so nothing here is synced.
/// </summary>
public partial class LightClue : Node3D
{
    [Export] public string Text { get; set; } = "?";

    private Label3D _label;

    public bool Lit => _label != null && _label.Visible;

    public override void _Ready()
    {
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
