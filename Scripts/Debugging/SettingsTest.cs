using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--settings-test" (any session): checks that camera choices change how the view turns, that volume
/// and graphics choices take effect and that choices survive a save and load. Uses its own files.
/// </summary>
public partial class SettingsTest : TestScenario
{
    protected override string Label => "Settings test";
    protected override bool CanStart => Game.Locals.Primary.Target != null;

    protected override Task Run()
    {
        var rig = Game.Locals.Primary;
        GameSettings.Path = "user://settings-test.cfg";

        GameSettings.InvertX = GameSettings.InvertY = false;
        rig.SetLook(0, -0.3f);
        rig.Turn(new Vector2(0.1f, 0.1f));
        bool normal = rig.Yaw < 0 && rig.Pitch < -0.3f;
        GameSettings.InvertX = GameSettings.InvertY = true;
        rig.SetLook(0, -0.3f);
        rig.Turn(new Vector2(0.1f, 0.1f));
        Report("inverted camera", normal && rig.Yaw > 0 && rig.Pitch > -0.3f);

        GameSettings.CameraEffects = false;
        rig.Shake(1f);
        rig.Kick(9f);
        bool still = rig.ShakeNow == 0 && rig.FovKickNow == 0;
        GameSettings.CameraEffects = true;
        rig.Shake(0.01f);
        Report("camera effects can be turned off", still && rig.ShakeNow > 0);

        GameSettings.Volume = 0.5f;
        GameSettings.ApplyVolume();
        Report("volume", Mathf.IsEqualApprox(AudioServer.GetBusVolumeDb(0), Mathf.LinearToDb(0.5f)));

        GameSettings.MouseSensitivity = 2f;
        GameSettings.Save();
        GameSettings.MouseSensitivity = 1f;
        GameSettings.InvertY = false;
        GameSettings.Load();
        Report("save and load", GameSettings.MouseSensitivity == 2f && GameSettings.InvertY);
        GameSettings.CameraEffects = false;
        GameSettings.Save();
        GameSettings.CameraEffects = true;
        GameSettings.Load();
        Report("camera effects choice is saved", !GameSettings.CameraEffects);
        GameSettings.CameraEffects = true;
        DirAccess.RemoveAbsolute(GameSettings.Path);
        TestVideo();
        TestBindings();
        TestLanguage();
        return Task.CompletedTask;
    }

    private void TestLanguage()
    {
        TranslationServer.SetLocale("pt_BR");
        bool translated = Loc.T("Settings") == "Configurações" &&
                          Loc.T("following {0}", "Heavy") == "seguindo Pesada";
        TranslationServer.SetLocale("en");
        Report("language", translated && Loc.T("Settings") == "Settings");
    }

    private void TestBindings()
    {
        Bindings.Path = "user://bindings-test.cfg";
        Bindings.Reset();
        var jump = Bindings.KeyOf(InputSetup.Jump);
        var grab = Bindings.KeyOf(InputSetup.Grab);
        Bindings.Set(InputSetup.Jump, grab); // taken by grab: the two must swap
        var press = new InputEventKey { PhysicalKeycode = Key.F, Pressed = true };
        Report("rebinding", Bindings.KeyOf(InputSetup.Grab) == jump &&
                            InputMap.EventIsAction(press, InputSetup.Jump) && !InputMap.EventIsAction(press, InputSetup.Grab));

        Bindings.Set(InputSetup.Jump, InputCode.Of(Key.Escape));
        bool reserved = Bindings.KeyOf(InputSetup.Jump) == grab;
        Bindings.Save();
        Bindings.Reset();
        bool wasReset = Bindings.KeyOf(InputSetup.Jump) == jump;
        Bindings.Load();
        Report("bindings save and load", reserved && wasReset && Bindings.KeyOf(InputSetup.Jump) == grab);
        DirAccess.RemoveAbsolute(Bindings.Path);
        Bindings.Reset();
    }

    private void TestVideo()
    {
        VideoSettings.Path = "user://video-test.cfg";
        var sun = new DirectionalLight3D { ShadowEnabled = true };
        VideoSettings.Shadows = ShadowQuality.Off;
        VideoSettings.Msaa = Viewport.Msaa.Msaa4X;
        VideoSettings.RenderScale = 0.75f;
        VideoSettings.MaxFps = 60;
        AddChild(sun); // a light that appears later must follow the choice too
        Game.Video.Apply();
        var view = GetViewport();
        Report("graphics apply", !sun.ShadowEnabled && view.Msaa3D == Viewport.Msaa.Msaa4X &&
                                 Mathf.IsEqualApprox(view.Scaling3DScale, 0.75f) && Engine.MaxFps == 60);

        VideoSettings.Save();
        VideoSettings.MaxFps = 0;
        VideoSettings.Shadows = ShadowQuality.High;
        VideoSettings.Load();
        Report("graphics save and load", VideoSettings.MaxFps == 60 && VideoSettings.Shadows == ShadowQuality.Off);
        DirAccess.RemoveAbsolute(VideoSettings.Path);
        sun.QueueFree();
    }
}
