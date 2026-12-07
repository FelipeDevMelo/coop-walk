using Godot;
using System.Collections.Generic;

namespace CoopWalk.UI;

/// <summary>
/// A menu made of pages, one visible at a time. The first page added is home; Back returns to it
/// and gives focus back to the button that opened the page, so gamepad players never lose their place.
/// </summary>
public partial class PageStack : VBoxContainer
{
    private readonly Dictionary<string, VBoxContainer> _pages = new();
    private string _home;
    private Control _returnFocus;

    public string Current { get; private set; }
    /// <summary>Raised once the new page is visible and before focus moves, so the menu can restyle itself.</summary>
    public event System.Action PageChanged;

    public VBoxContainer AddPage(string name)
    {
        var page = new VBoxContainer { Visible = false };
        page.AddThemeConstantOverride("separation", 12);
        _pages[name] = page;
        _home ??= name;
        AddChild(page);
        return page;
    }

    public void Open(string name)
    {
        if (Current == _home && name != _home) _returnFocus = GetViewport()?.GuiGetFocusOwner();
        foreach (var (key, page) in _pages) page.Visible = key == name;
        Current = name;
        PageChanged?.Invoke();

        var returned = name == _home && IsInstanceValid(_returnFocus) && _returnFocus.IsVisibleInTree()
            ? _returnFocus
            : null;
        var focus = returned ?? FirstFocusable(_pages[name]);
        if (name == _home) _returnFocus = null;
        // Deferred: the page only becomes visible (and focusable) after this frame's layout
        if (focus != null) Callable.From(() => focus.GrabFocus()).CallDeferred();
        // A page opens at its top. Following the focus alone can run before the layout settles and
        // leave the first button scrolled out of sight.
        if (focus != returned && GetParent() is ScrollContainer scroll)
            scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, 0);
    }

    public void OpenHome() => Open(_home);

    /// <summary>Goes back to the home page. False when already there.</summary>
    public bool Back()
    {
        if (Current == _home) return false;
        Open(_home);
        return true;
    }

    private static Control FirstFocusable(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Control { Visible: true } control)
            {
                if (control.FocusMode == Control.FocusModeEnum.All && control is not BaseButton { Disabled: true })
                    return control;
                if (FirstFocusable(control) is { } inner) return inner;
            }
        }
        return null;
    }
}
