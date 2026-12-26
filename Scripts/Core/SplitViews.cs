using Godot;
using System.Collections.Generic;

namespace CoopWalk.Core;

/// <summary>
/// Lays out the local players' views: one camera fills the window; 2 go side by side, 3 or 4 in a 2x2
/// grid. The camera rigs are only moved between layouts, so nobody's view jumps when a friend joins or leaves.
/// </summary>
public partial class SplitViews : Node
{
    private CanvasLayer _layer;

    public void Show(IReadOnlyList<LocalSlot> slots)
    {
        foreach (var slot in slots) slot.Rig.GetParent()?.RemoveChild(slot.Rig);
        _layer?.QueueFree();
        _layer = null;

        if (slots.Count == 1) AddChild(slots[0].Rig);
        else BuildGrid(slots);
        foreach (var slot in slots) slot.Rig.TakeView();
    }

    private void BuildGrid(IReadOnlyList<LocalSlot> slots)
    {
        _layer = new CanvasLayer { Layer = -1 };
        AddChild(_layer);
        var gaps = new ColorRect { Color = UiTheme.Ink }; // shows as the lines between the views
        gaps.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(gaps);
        var grid = new GridContainer { Columns = 2 };
        grid.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        _layer.AddChild(grid);

        for (int i = 0; i < slots.Count; i++)
        {
            var container = Quarter(new SubViewportContainer { Stretch = true });
            grid.AddChild(container);
            var viewport = new SubViewport { Name = $"Player{slots[i].Seat + 1}View", AudioListenerEnable3D = i == 0 };
            container.AddChild(viewport);
            viewport.AddChild(slots[i].Rig);
        }
        // Fill the fourth quarter so the layout stays a clean 2x2 grid
        if (slots.Count == 3) grid.AddChild(Quarter(new ColorRect { Color = UiTheme.Ink }));
    }

    private static T Quarter<T>(T control) where T : Control
    {
        control.SizeFlagsHorizontal = control.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return control;
    }
}
