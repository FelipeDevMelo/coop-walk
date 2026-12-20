using Godot;

namespace CoopWalk.Core;

/// <summary>
/// The player's camera, sound and language choices, saved in user://settings.cfg so they survive leaving a
/// session and restarting the game. They belong to this machine: split-screen players share them.
/// Voice chat options live in <see cref="VoiceSettings"/>.
/// </summary>
public static class GameSettings
{
    private const string Section = "settings";
    private const int MasterBus = 0;

    /// <summary>Where the choices are saved; tests point it elsewhere so they never touch the player's.</summary>
    public static string Path { get; set; } = "user://settings.cfg";

    /// <summary>Multipliers over the default camera speed.</summary>
    public static float MouseSensitivity { get; set; } = 1f;
    public static float StickSensitivity { get; set; } = 1f;

    public static bool InvertX { get; set; }
    public static bool InvertY { get; set; }

    /// <summary>Camera shake on hard landings and the wider view while dashing; off for those who find them uncomfortable.</summary>
    public static bool CameraEffects { get; set; } = true;

    /// <summary>Linear volume of everything the game plays, 0..1.</summary>
    public static float Volume { get; set; } = 1f;

    /// <summary>Locale of the texts, one of <see cref="Loc.Languages"/>.</summary>
    public static string Language { get; set; } = "en";

    /// <summary>A camera movement (x right, y down) with the inversion choices applied.</summary>
    public static Vector2 Look(Vector2 movement) =>
        new(InvertX ? -movement.X : movement.X, InvertY ? -movement.Y : movement.Y);

    public static void ApplyVolume() =>
        AudioServer.SetBusVolumeDb(MasterBus, Mathf.LinearToDb(Mathf.Max(Volume, 0.0001f)));

    public static void Load()
    {
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok) return;
        MouseSensitivity = file.GetValue(Section, "mouse_sensitivity", MouseSensitivity).AsSingle();
        StickSensitivity = file.GetValue(Section, "stick_sensitivity", StickSensitivity).AsSingle();
        InvertX = file.GetValue(Section, "invert_x", InvertX).AsBool();
        InvertY = file.GetValue(Section, "invert_y", InvertY).AsBool();
        CameraEffects = file.GetValue(Section, "camera_effects", CameraEffects).AsBool();
        Volume = file.GetValue(Section, "volume", Volume).AsSingle();
        Language = file.GetValue(Section, "language", Language).AsString();
    }

    public static void Save()
    {
        var file = new ConfigFile();
        file.SetValue(Section, "mouse_sensitivity", MouseSensitivity);
        file.SetValue(Section, "stick_sensitivity", StickSensitivity);
        file.SetValue(Section, "invert_x", InvertX);
        file.SetValue(Section, "invert_y", InvertY);
        file.SetValue(Section, "camera_effects", CameraEffects);
        file.SetValue(Section, "volume", Volume);
        file.SetValue(Section, "language", Language);
        var error = file.Save(Path);
        if (error != Error.Ok) GD.Print($"Could not save settings: {error}");
    }
}
