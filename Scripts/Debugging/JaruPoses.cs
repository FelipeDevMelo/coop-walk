using CoopWalk.Fairies;
using Godot;

namespace CoopWalk.Debugging;

/// <summary>
/// Photo booth for Jaru's poses: shows the cel-shaded model in each animation state, close up, and
/// saves one picture per pose to user://jaru-poses/, then quits. Run the scene directly:
///   godot --path . res://Scripts/Debugging/JaruPoses.tscn
/// </summary>
public partial class JaruPoses : Node3D
{
    private static readonly (string Name, JaruModel.State State, float Seconds, int Throw)[] Shots =
    {
        ("idle", new(false, 0, false, false, false, false, 0), 1.3f, 0),
        ("walk", new(false, 4.5f, false, false, false, false, 0), 1.25f, 0),
        ("fly", new(true, 0, false, false, false, false, 0), 1.0f, 0),
        ("lift-stone", new(false, 0, true, false, false, false, 0), 1.0f, 0),
        ("lift-stone-walk", new(false, 3f, true, false, false, false, 0), 1.1f, 0),
        ("charge-stone", new(false, 0, true, false, false, false, 1), 1.0f, 0),
        ("throw-stone", new(false, 0, false, false, false, false, 0), 0.12f, 1),
        ("hold-small", new(false, 0, false, true, false, false, 0), 1.0f, 0),
        ("charge-small", new(false, 0, false, true, false, false, 1), 1.0f, 0),
        ("throw-small", new(false, 0, false, false, false, false, 0), 0.1f, 2),
        ("hang", new(false, 0, false, false, true, false, 0), 1.0f, 0),
        ("cling", new(false, 0, false, false, false, true, 0), 1.0f, 0),
    };

    public override async void _Ready()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("9fc7d6"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("7a8fa8"),
            AmbientLightEnergy = 0.6f, TonemapMode = Godot.Environment.ToneMapper.Linear,
        };
        AddChild(new WorldEnvironment { Environment = env });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-40, 150, 0), LightColor = new Color("fff4e2"), ShadowEnabled = true,
        });
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 2, BottomRadius = 2, Height = 0.05f },
            Position = new Vector3(0, -0.025f, 0),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("e3d3b0") },
        });
        var cam = new Camera3D { Fov = 32 };
        AddChild(cam);
        cam.Position = new Vector3(-2.6f, 1.6f, -3.6f);
        cam.LookAt(new Vector3(0, 1.0f, 0));

        DirAccess.MakeDirRecursiveAbsolute("user://jaru-poses");
        foreach (var shot in Shots)
        {
            var jaru = new JaruModel();
            AddChild(jaru);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            const float dt = 1f / 60;
            if (shot.Throw > 0)
            {
                // A throw starts from the charged pose
                var charged = new JaruModel.State(false, 0, shot.Throw == 1, shot.Throw == 2, false, false, 1);
                for (int i = 0; i < 60; i++) jaru.Pose(dt, charged);
                jaru.StartThrow(shot.Throw == 2);
            }
            for (float t = 0; t < shot.Seconds; t += dt) jaru.Pose(dt, shot.State);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"user://jaru-poses/{shot.Name}.png");
            GD.Print($"Jaru pose: {shot.Name}");
            jaru.QueueFree();
        }
        GD.Print("Jaru poses saved to ", ProjectSettings.GlobalizePath("user://jaru-poses"));
        GetTree().Quit();
    }
}
