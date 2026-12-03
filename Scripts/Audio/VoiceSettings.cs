using Godot;

namespace CoopWalk.Audio;

/// <summary>
/// The player's voice chat choices, saved in user://voice.cfg so they survive leaving a session
/// (the scene reloads) and restarting the game.
/// </summary>
public static class VoiceSettings
{
    private const string Path = "user://voice.cfg";
    private const string Section = "voice";
    private const float MeterFloorDb = -60f;

    public static bool OpenMic { get; set; }

    /// <summary>0..1: higher picks up quieter speech in open mic.</summary>
    public static float Sensitivity { get; set; } = 0.6f;

    /// <summary>Multiplier applied to the microphone before sending.</summary>
    public static float MicGain { get; set; } = 1f;

    /// <summary>Linear volume of the other players' voices.</summary>
    public static float VoiceVolume { get; set; } = 1f;

    public static string InputDevice { get; set; } = "Default";

    /// <summary>Meter level above which open mic transmits.</summary>
    public static float Threshold => 1f - Sensitivity;

    /// <summary>Maps an RMS amplitude to 0..1 in decibels, closer to how loudness is heard.</summary>
    public static float MeterLevel(float rms) =>
        Mathf.Clamp(1f - Mathf.LinearToDb(Mathf.Max(rms, 0.000001f)) / MeterFloorDb, 0f, 1f);

    public static void Load()
    {
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok) return;
        OpenMic = file.GetValue(Section, "open_mic", OpenMic).AsBool();
        Sensitivity = file.GetValue(Section, "sensitivity", Sensitivity).AsSingle();
        MicGain = file.GetValue(Section, "mic_gain", MicGain).AsSingle();
        VoiceVolume = file.GetValue(Section, "voice_volume", VoiceVolume).AsSingle();
        InputDevice = file.GetValue(Section, "input_device", InputDevice).AsString();
    }

    public static void Save()
    {
        var file = new ConfigFile();
        file.SetValue(Section, "open_mic", OpenMic);
        file.SetValue(Section, "sensitivity", Sensitivity);
        file.SetValue(Section, "mic_gain", MicGain);
        file.SetValue(Section, "voice_volume", VoiceVolume);
        file.SetValue(Section, "input_device", InputDevice);
        var error = file.Save(Path);
        if (error != Error.Ok) GD.Print($"Could not save voice settings: {error}");
    }
}
