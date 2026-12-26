using Godot;

namespace CoopWalk.UI;

/// <summary>
/// Keeps a single choice marked in every menu. Buttons look the same under the mouse and with the focus, so
/// the two must never be on different ones: while the mouse is in use the focus follows it, and while the
/// keyboard or a gamepad is, a mouse left lying over a button marks nothing.
/// </summary>
public partial class MenuPointer : CanvasLayer
{
    private const float StickMoved = 0.5f;

    // In front of every menu. It only catches the mouse between a key press and the next mouse event, so it
    // never swallows a click.
    private Control _shield;
    private bool _pointing;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; // the pause menu stops the tree
        Layer = 100;
        _shield = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        _shield.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_shield);
    }

    // Runs before the controls get the event
    public override void _Input(InputEvent @event)
    {
        // A repeated position (below, or by the engine when a layout changes): nobody moved the mouse
        if (@event is InputEventMouseMotion { Relative: var moved } && moved == Vector2.Zero) return;
        if (@event is InputEventMouse) SetPointing(true);
        else if (@event is InputEventKey { Pressed: true } or InputEventJoypadButton { Pressed: true }
            || (@event is InputEventJoypadMotion motion && Mathf.Abs(motion.AxisValue) > StickMoved))
            SetPointing(false);
    }

    // Every frame, since a page can also open under a mouse that is not moving
    public override void _Process(double delta)
    {
        if (!_pointing || Input.MouseMode != Input.MouseModeEnum.Visible || Input.GetMouseButtonMask() != 0) return;
        var hovered = GetViewport().GuiGetHoveredControl();
        if (hovered is not (BaseButton { Disabled: false } or Slider) || hovered.FocusMode != Control.FocusModeEnum.All) return;
        // Brushing past a button must not take the keyboard from someone typing
        if (hovered.HasFocus(true) || GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
        FocusInPlace(hovered);
    }

    private void SetPointing(bool pointing)
    {
        if (_pointing == pointing) return;
        _pointing = pointing;
        _shield.MouseFilter = pointing ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        Callable.From(LookUnderMouse).CallDeferred(); // not while this event is still on its way
    }

    /// <summary>Repeats the mouse's position; otherwise what was under it stays marked until it moves again.</summary>
    private void LookUnderMouse()
    {
        var at = GetViewport().GetMousePosition();
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, inLocalCoords: true);
    }

    /// <summary>Focuses without scrolling: a list moving under the mouse would drag the focus along with it.</summary>
    private static void FocusInPlace(Control control)
    {
        ScrollContainer scroll = null;
        for (var node = control.GetParent(); node != null && scroll == null; node = node.GetParent())
            scroll = node as ScrollContainer;
        bool follows = scroll?.FollowFocus ?? false;
        if (follows) scroll.FollowFocus = false;
        control.GrabFocus();
        if (follows) scroll.FollowFocus = true;
    }
}
