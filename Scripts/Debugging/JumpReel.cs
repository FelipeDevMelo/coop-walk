using Godot;
using System.Threading.Tasks;

namespace CoopWalk.Debugging;

/// <summary>
/// "--jump-reel" (the test course, hosting, windowed; record it with Godot's --write-movie): every fairy in turn
/// taps a hop, makes a full jump and flies, beside a ruler marked every metre, with a caption saying
/// which. For comparing the feel of two builds by eye: run the same reel on each and put them side by side.
/// </summary>
public partial class JumpReel : TestScenario
{
    private readonly Label _caption = new()
    {
        Position = new Vector2(24, 80),
        LabelSettings = new LabelSettings { FontSize = 34, OutlineSize = 10, OutlineColor = Colors.Black },
    };

    protected override string Label => "Jump reel";
    protected override bool CanStart => Game.Levels.Current != null && Game.Locals.Primary.Target != null;

    protected override async Task Run()
    {
        var level = Game.Levels.Current;
        var slot = Game.Locals.Slots[0];
        var layer = new CanvasLayer { Layer = 100 };
        layer.AddChild(_caption);
        AddChild(layer);
        foreach (var child in slot.Rig.GetChildren())
            if (child is CanvasLayer hud) hud.Visible = false; // the hint chips cover her feet
        var spot = level.SpawnPoint + new Vector3(0, 0.2f, 3);
        BuildRuler(level, spot + new Vector3(1.6f, -0.2f, 0));
        await Wait(1);

        for (int i = 0; i < FairyCatalog.Count; i++)
        {
            var me = slot.Rig.Target;
            string name = me.Stats.DisplayName;
            Place(me, spot);
            slot.Rig.SetLook(0, -0.4f); // looking down enough to see her feet
            await Wait(0.6);

            _caption.Text = $"{name}: quick tap";
            await Hold(0.06);
            await Wait(1.1);

            _caption.Text = $"{name}: full jump";
            await Hold(0.5);
            await Wait(1.1);

            _caption.Text = $"{name}: flight (press again in the air and hold)";
            Input.ActionPress(InputSetup.Jump);
            await Wait(0.12);
            Input.ActionRelease(InputSetup.Jump);
            await Wait(0.08);
            Input.ActionPress(InputSetup.Jump);
            await Wait(3.3);
            Input.ActionRelease(InputSetup.Jump);
            await Wait(1.2);

            Game.Roster.SwapToNextBot(slot);
            await Wait(0.4);
        }
        GetTree().Quit();
    }

    private async Task Hold(double seconds)
    {
        Input.ActionPress(InputSetup.Jump);
        await Wait(seconds);
        Input.ActionRelease(InputSetup.Jump);
    }

    /// <summary>A pole in alternating colours, one metre a segment, up to six metres.</summary>
    private static void BuildRuler(Node level, Vector3 foot)
    {
        for (int m = 0; m < 6; m++)
            level.AddChild(new MeshInstance3D
            {
                Position = foot + new Vector3(0, m + 0.5f, 0),
                Mesh = new BoxMesh { Size = new Vector3(0.14f, 1f, 0.14f) },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = m % 2 == 0 ? new Color("FFFFFF") : new Color("FF7A1A"),
                },
            });
    }
}
