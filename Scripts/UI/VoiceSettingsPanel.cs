using Godot;

namespace CoopWalk.UI;

/// <summary>
/// Voice chat options, shown in the main menu and the pause menu: talk mode, microphone,
/// sensitivity with a live level meter, microphone gain and the volume of friends' voices.
/// </summary>
public partial class VoiceSettingsPanel : VBoxContainer
{
    public VoiceChat Voice { get; set; }

    private OptionButton _mode;
    private OptionButton _device;
    private ProgressBar _meter;
    private Label _meterText;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);

        _mode = UiTheme.AddRow(this, "Talk mode", new OptionButton());
        _mode.AddItem("Push to talk (hold T)");
        _mode.AddItem("Open mic (voice activation)");
        _mode.ItemSelected += index => Voice.OpenMic = index == 1;

        _device = UiTheme.AddRow(this, "Microphone", new OptionButton { ClipText = true });
        _device.ItemSelected += index => Voice.SelectInputDevice(_device.GetItemText((int)index));

        AddSlider("Sensitivity", 0, 100, VoiceSettings.Sensitivity, v => VoiceSettings.Sensitivity = v);
        _meter = UiTheme.AddRow(this, "Mic level", new ProgressBar
        {
            MaxValue = 1, Step = 0.01, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 18),
        });
        _meterText = UiTheme.AddLabel(this, "", UiTheme.Hint);

        AddSlider("Mic volume", 25, 400, VoiceSettings.MicGain, v => VoiceSettings.MicGain = v);
        AddSlider("Friends' voices", 0, 200, VoiceSettings.VoiceVolume, v =>
        {
            VoiceSettings.VoiceVolume = v;
            Voice.ApplyVoiceVolume();
        });

        VisibilityChanged += Refresh;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        bool passes = Voice.InputLevel > VoiceSettings.Threshold;
        _meter.Value = Voice.InputLevel;
        _meter.Modulate = passes ? new Color(0.6f, 0.95f, 0.5f) : UiTheme.Muted;
        _meterText.Text = passes
            ? "Loud enough: open mic would send this."
            : "Speak normally and raise the sensitivity until the bar turns green.";
    }

    /// <summary>Microphones can be plugged in and M changes the mode while the page is closed.</summary>
    private void Refresh()
    {
        if (!IsVisibleInTree()) return;
        _mode.Select(Voice.OpenMic ? 1 : 0);
        _device.Clear();
        foreach (var name in AudioServer.GetInputDeviceList())
        {
            _device.AddItem(name);
            if (name == AudioServer.InputDevice) _device.Select(_device.ItemCount - 1);
        }
    }

    /// <summary>A percentage slider; the setting is the percentage divided by 100.</summary>
    private void AddSlider(string label, int min, int max, float value, System.Action<float> apply)
    {
        var slider = new HSlider
        {
            MinValue = min, MaxValue = max, Step = 5, Value = value * 100,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(0, 24),
        };
        UiTheme.AddRow(this, label, slider);
        var number = new Label { Text = $"{slider.Value}%", CustomMinimumSize = new Vector2(60, 0) };
        slider.GetParent().AddChild(number);
        slider.ValueChanged += v =>
        {
            number.Text = $"{v}%";
            apply((float)v / 100f);
            VoiceSettings.Save();
        };
    }
}
