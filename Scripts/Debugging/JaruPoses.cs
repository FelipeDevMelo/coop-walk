using CoopWalk.Fairies;
using Godot;

namespace CoopWalk.Debugging;

/// <summary>
/// Photo booth for Jaru's poses: shows the cel-shaded model in each animation state, close up, and
/// saves one picture per pose to user://jaru-poses/, then quits. Run the scene directly:
///   godot --path . res://Scripts/Debugging/JaruPoses.tscn
/// With "-- --animation" it plays the states one after another (with a stone and Small as props)
/// and saves every frame to user://jaru-anim/ instead, for a GIF.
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

        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--animation") >= 0)
        {
            await Animation();
            GetTree().Quit();
            return;
        }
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

    // ---------------------------------------------------------------- animation strip for a GIF

    private enum Prop { None, Stone, Small }

    private static readonly (string Label, JaruModel.State State, float Seconds, Prop Prop, int Throw)[] Timeline =
    {
        ("idle", new(false, 0, false, false, false, false, 0), 2.0f, Prop.None, 0),
        ("walk", new(false, 4.5f, false, false, false, false, 0), 2.4f, Prop.None, 0),
        ("fly", new(true, 0, false, false, false, false, 0), 2.0f, Prop.None, 0),
        ("lift a stone", new(false, 0, true, false, false, false, 0), 1.4f, Prop.Stone, 0),
        ("charge", new(false, 0, true, false, false, false, 1), 1.0f, Prop.Stone, 0),
        ("throw", new(false, 0, false, false, false, false, 0), 1.0f, Prop.Stone, 1),
        ("hold Sumare", new(false, 0, false, true, false, false, 0), 1.4f, Prop.Small, 0),
        ("charge", new(false, 0, false, true, false, false, 1), 1.0f, Prop.Small, 0),
        ("throw", new(false, 0, false, false, false, false, 0), 1.0f, Prop.Small, 2),
        ("hang on a rope", new(false, 0, false, false, true, false, 0), 1.6f, Prop.None, 0),
        ("cling to a wall", new(false, 0, false, false, false, true, 0), 1.6f, Prop.None, 0),
    };

    private async System.Threading.Tasks.Task Animation()
    {
        DirAccess.MakeDirRecursiveAbsolute("user://jaru-anim");
        var jaru = new JaruModel();
        AddChild(jaru);
        var stone = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.4f, Height = 0.7f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("a08a72") },
            Visible = false,
        };
        AddChild(stone);
        var small = GD.Load<PackedScene>("res://Assets/Models/fairy_small.glb").Instantiate<Node3D>();
        small.Scale = Vector3.One * 0.55f;
        small.Visible = false;
        AddChild(small);
        var label = new Label { Position = new Vector2(30, 24) };
        label.AddThemeFontSizeOverride("font_size", 40);
        label.AddThemeColorOverride("font_color", new Color("1d3a30"));
        var layer = new CanvasLayer();
        layer.AddChild(label);
        AddChild(layer);
        var cam = GetViewport().GetCamera3D();
        cam.Fov = 36;
        cam.Position = new Vector3(-3.3f, 2.0f, -4.6f);
        cam.LookAt(new Vector3(0, 1.3f, 0));
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        const float frame = 1f / 20, dt = frame / 3;
        int n = 0;
        foreach (var step in Timeline)
        {
            label.Text = step.Label;
            if (step.Throw > 0) jaru.StartThrow(step.Throw == 2);
            for (float t = 0; t < step.Seconds; t += frame)
            {
                for (int k = 0; k < 3; k++) jaru.Pose(dt, step.State);
                // Props: the stone floats in front while lifted, goes up with the wind-up, flies off when thrown
                stone.Visible = step.Prop == Prop.Stone;
                float up = step.State.Charge > 0 ? Mathf.Min(1, t * 3) : 0;
                stone.Position = step.Throw == 1
                    ? new Vector3(0, 2.2f + 3f * t - 6f * t * t, -0.9f - 7f * t)
                    : new Vector3(0, 0.75f + 1.5f * up, -0.85f + 0.5f * up);
                small.Visible = step.Prop == Prop.Small;
                small.Position = step.Throw == 2
                    ? new Vector3(0, 2.3f + 3f * t - 6f * t * t, -0.4f - 7f * t)
                    : new Vector3(0, 1.88f + 0.05f * up, 0.15f * up);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng($"user://jaru-anim/f{n++:0000}.png");
            }
        }
        GD.Print($"Jaru animation: {n} frames saved to ", ProjectSettings.GlobalizePath("user://jaru-anim"));
    }
}
