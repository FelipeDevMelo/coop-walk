using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--settings-test" (any session): checks that camera choices change how the view turns, that the
/// volume reaches the audio bus and that choices survive a save and load. Uses its own file.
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

        GameSettings.Volume = 0.5f;
        GameSettings.ApplyVolume();
        Report("volume", Mathf.IsEqualApprox(AudioServer.GetBusVolumeDb(0), Mathf.LinearToDb(0.5f)));

        GameSettings.MouseSensitivity = 2f;
        GameSettings.Save();
        GameSettings.MouseSensitivity = 1f;
        GameSettings.InvertY = false;
        GameSettings.Load();
        Report("save and load", GameSettings.MouseSensitivity == 2f && GameSettings.InvertY);
        DirAccess.RemoveAbsolute(GameSettings.Path);
        return Task.CompletedTask;
    }
}
