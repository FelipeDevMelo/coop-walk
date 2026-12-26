using Godot;
using System;
using System.Collections.Generic;

namespace CoopWalk.UI;

/// <summary>
/// The list of which device each player at this machine will get. A row is changed with its
/// button (click, A or Enter) or with left and right; the rules live in <see cref="DevicePlan"/>.
/// It follows gamepads being plugged in and out while shown.
/// </summary>
public partial class DevicePicker : VBoxContainer
{
    private const float StickPress = 0.5f;
    private const float StickRelease = 0.3f;

    public DevicePlan Plan { get; set; }
    public Func<int> PlayerCount { get; set; }

    /// <summary>One player uses every device, so there is nothing to choose.</summary>
    public bool HideWhenAlone { get; set; }

    private readonly List<Button> _buttons = new();
    private Label _hint;
    private bool _stickTilted;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 6);
        for (int i = 0; i < Game.MaxPlayers; i++)
        {
            int player = i;
            var button = UiRows.AddRow(this, Loc.T("Player {0}", i + 1), new Button { ClipText = true });
            button.Pressed += () => Cycle(player, 1);
            button.GuiInput += @event => OnRowInput(player, button, @event);
            _buttons.Add(button);
        }
        _hint = UiTheme.AddLabel(this, "", UiTheme.Hint);
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree()) Refresh();
    }

    private void Refresh()
    {
        var pads = InputSetup.Gamepads();
        int players = PlayerCount();
        bool alone = HideWhenAlone && players == 1;
        _hint.Visible = !alone;
        var devices = Plan.Resolve(players, pads);
        for (int i = 0; i < _buttons.Count; i++)
        {
            _buttons[i].GetParent<Control>().Visible = i < players && !alone;
            if (i < players) _buttons[i].Text = $"<   {Describe(devices[i])}   >";
        }
        _hint.Text = Loc.T("Gamepads connected: {0}. Left / right, A or Enter changes a device.", pads.Count);
    }

    private static string Describe(InputDevice device)
    {
        if (!device.IsGamepad) return device.Name;
        var model = Input.GetJoyName(device.Pad);
        return string.IsNullOrEmpty(model) ? device.Name : $"{device.Name}: {model}";
    }

    private void Cycle(int player, int step)
    {
        Plan.Cycle(player, step, PlayerCount(), InputSetup.Gamepads());
        Refresh();
    }

    private void OnRowInput(int player, Control button, InputEvent @event)
    {
        int step;
        if (@event is InputEventJoypadMotion { Axis: JoyAxis.LeftX } stick)
        {
            // A stick sends a stream of values: one step per tilt
            if (Mathf.Abs(stick.AxisValue) < StickRelease) _stickTilted = false;
            else if (!_stickTilted && Mathf.Abs(stick.AxisValue) >= StickPress)
            {
                _stickTilted = true;
                Cycle(player, Math.Sign(stick.AxisValue));
            }
            button.AcceptEvent();
            return;
        }
        if (@event.IsActionPressed("ui_left")) step = -1;
        else if (@event.IsActionPressed("ui_right")) step = 1;
        else return;
        Cycle(player, step);
        button.AcceptEvent();
    }
}
