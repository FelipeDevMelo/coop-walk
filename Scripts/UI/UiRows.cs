using Godot;

namespace CoopWalk.UI;

/// <summary>Rows of a form page: a label on the left and its control on the right.</summary>
public static class UiRows
{
    /// <summary>A "Name: [control]" row, the label in a fixed-width column so rows line up.</summary>
    public static T AddRow<T>(Node parent, string label, T control) where T : Control
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        row.AddChild(new Label { Text = label, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(236, 0), ThemeTypeVariation = UiTheme.Hint });
        control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(control);
        parent.AddChild(row);
        return control;
    }

    /// <summary>
    /// A labelled percentage slider; the value is the percentage divided by 100. It reads the value
    /// again whenever it is shown, since another menu's copy of the page may have changed it.
    /// </summary>
    public static void AddPercentSlider(Node parent, string label, int min, int max, System.Func<float> read, System.Action<float> apply)
    {
        var slider = AddRow(parent, label, new HSlider
        {
            MinValue = min, MaxValue = max, Step = 5, Value = read() * 100,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(0, 30),
        });
        var number = new Label { Text = $"{slider.Value}%", CustomMinimumSize = new Vector2(60, 0) };
        slider.GetParent().AddChild(number);
        slider.VisibilityChanged += () =>
        {
            slider.SetValueNoSignal(read() * 100);
            number.Text = $"{slider.Value}%";
        };
        slider.ValueChanged += v =>
        {
            number.Text = $"{v}%";
            apply((float)v / 100f);
        };
    }

    /// <summary>A labelled on/off switch that reads its value again whenever it is shown.</summary>
    public static void AddToggle(Node parent, string label, System.Func<bool> read, System.Action<bool> apply)
    {
        var toggle = AddRow(parent, label, new CheckButton { ButtonPressed = read() });
        toggle.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        toggle.VisibilityChanged += () => toggle.SetPressedNoSignal(read());
        toggle.Toggled += on => apply(on);
    }
}
