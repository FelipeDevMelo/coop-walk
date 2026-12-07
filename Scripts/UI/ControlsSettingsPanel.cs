using Godot;
using System.Collections.Generic;

namespace CoopWalk.UI;

/// <summary>
/// Key and button rebinding: pick a cell, then press the new input. Esc or Start cancels. While
/// waiting, it swallows all input so the press does not also act on the menu or the game.
/// </summary>
public partial class ControlsSettingsPanel : VBoxContainer
{
    private const float TriggerPress = 0.6f;

    private readonly List<System.Action> _refresh = new();
    private Label _help;
    private Button _waiting;
    private string _action;
    private bool _forPad;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        _help = UiTheme.AddLabel(this, "", UiTheme.Hint);

        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 6);
        AddChild(grid);
        foreach (var head in new[] { "Action", "Keyboard + mouse", "Gamepad" })
            grid.AddChild(new Label { Text = head, ThemeTypeVariation = UiTheme.Hint });
        foreach (var binding in Bindings.All)
        {
            grid.AddChild(new Label { Text = binding.Label, SizeFlagsHorizontal = SizeFlags.ExpandFill });
            AddCell(grid, binding.Action, forPad: false);
            if (binding.DefaultPad == InputCode.None) grid.AddChild(new Label { Text = "Left stick", ThemeTypeVariation = UiTheme.Hint });
            else AddCell(grid, binding.Action, forPad: true);
        }

        UiTheme.AddButton(this, "Reset to defaults", () =>
        {
            Bindings.Reset();
            Bindings.Save();
            Refresh();
        });

        VisibilityChanged += () =>
        {
            _waiting = null; // leaving the page abandons the capture
            Refresh();
        };
        Refresh();
    }

    public override void _Input(InputEvent @event)
    {
        if (_waiting == null || !IsVisibleInTree()) return;
        if (@event is InputEventMouseMotion) return;
        GetViewport().SetInputAsHandled();

        if (@event is InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape } or
            InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start })
        {
            Finish(InputCode.None);
            return;
        }

        var code = @event switch
        {
            InputEventKey { Pressed: true, Echo: false } key when !_forPad => InputCode.Of(key.PhysicalKeycode),
            InputEventMouseButton { Pressed: true } mouse when !_forPad => InputCode.Of(mouse.ButtonIndex),
            InputEventJoypadButton { Pressed: true } button when _forPad => InputCode.Of(button.ButtonIndex),
            InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight } motion
                when _forPad && motion.AxisValue > TriggerPress => InputCode.Of(motion.Axis),
            _ => InputCode.None,
        };
        if (code != InputCode.None && !Bindings.IsReserved(code)) Finish(code);
    }

    private void AddCell(Node grid, string action, bool forPad)
    {
        var cell = new Button { CustomMinimumSize = new Vector2(150, 0) };
        grid.AddChild(cell);
        cell.Pressed += () =>
        {
            Refresh();
            (_waiting, _action, _forPad) = (cell, action, forPad);
            cell.Text = "Press...";
            _help.Text = forPad
                ? "Press a gamepad button or trigger. Start or Esc cancels."
                : "Press a key or mouse button. Esc cancels.";
        };
        _refresh.Add(() => cell.Text = (forPad ? Bindings.PadOf(action) : Bindings.KeyOf(action)).Name);
    }

    private void Finish(InputCode code)
    {
        Bindings.Set(_action, code);
        if (code != InputCode.None) Bindings.Save();
        _waiting = null;
        Refresh();
    }

    private void Refresh()
    {
        _help.Text = "Select a cell to change it. An input already in use swaps places.";
        foreach (var refresh in _refresh) refresh();
    }
}
