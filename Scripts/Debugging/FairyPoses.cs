using System;
using System.Collections.Generic;
using CoopWalk.Fairies;
using Godot;

namespace CoopWalk.Debugging;

/// <summary>
/// Photo booth for the cel-shaded fairies' poses: shows a model in each animation state, close up,
/// saves one picture per pose to user://fairy-poses/&lt;fairy&gt;/ and quits. Run the scene directly:
///   godot --path . res://Scripts/Debugging/FairyPoses.tscn -- --fairy=heavy|small|swift|lantern [--animation] [--side]
/// With --animation it plays the states one after another (with simple props) and saves every frame
/// to user://fairy-anim/&lt;fairy&gt;/ instead, for a GIF. --side films her from her left.
/// </summary>
public partial class FairyPoses : Node3D
{
    private enum Prop { None, Stone, Small, Frog, Plant }

    /// <summary>One state to show: how to pose the model each step, for how long, with what around it.</summary>
    private sealed record Shot(string Name, float Seconds, Action<ToonFairyModel, float> Pose,
        Action<ToonFairyModel> Start = null, Prop Prop = Prop.None, int Throw = 0, bool Charge = false, float Lift = 0);

    // ---------------------------------------------------------------- Jaru

    private static Shot J(string name, float seconds, JaruModel.State s, Prop prop = Prop.None, int toss = 0) =>
        new(name, seconds, (m, dt) => ((JaruModel)m).Pose(dt, s),
            toss > 0 ? m => ((JaruModel)m).StartThrow(toss == 2) : null, prop, toss, s.Charge > 0);

    private static readonly Shot[] Jaru =
    {
        J("idle", 2.0f, new(false, 0, false, false, false, false, 0)),
        J("walk", 2.4f, new(false, 4.5f, false, false, false, false, 0)),
        J("fly", 2.0f, new(true, 0, false, false, false, false, 0)),
        J("lift a stone", 1.4f, new(false, 0, true, false, false, false, 0), Prop.Stone),
        J("charge", 1.0f, new(false, 0, true, false, false, false, 1), Prop.Stone),
        J("throw", 1.0f, new(false, 0, false, false, false, false, 0), Prop.Stone, 1),
        J("hold Sumare", 1.4f, new(false, 0, false, true, false, false, 0), Prop.Small),
        J("charge", 1.0f, new(false, 0, false, true, false, false, 1), Prop.Small),
        J("throw", 1.0f, new(false, 0, false, false, false, false, 0), Prop.Small, 2),
        J("hang on a rope", 1.6f, new(false, 0, false, false, true, false, 0)),
        J("cling to a wall", 1.6f, new(false, 0, false, false, false, true, 0)),
    };

    // ---------------------------------------------------------------- Sumare

    private static Shot S(string name, float seconds, SumareModel.State s, Prop prop = Prop.None, float lift = 0) =>
        new(name, seconds, (m, dt) => ((SumareModel)m).Pose(dt, s), Prop: prop, Lift: lift);

    private static readonly Shot[] Sumare =
    {
        S("idle", 2.0f, new(false, 0, false, false, false, false, false)),
        S("walk", 2.4f, new(false, 5f, false, false, false, false, false)),
        S("fly", 2.0f, new(true, 0, false, false, false, false, false), lift: 0.4f),
        S("listen to an animal", 2.0f, new(false, 0, false, false, false, false, true)),
        S("ride the frog", 2.0f, new(false, 0, false, false, true, false, true), Prop.Frog, 0.5f),
        S("pull the tongue", 1.6f, new(false, 0, false, false, true, true, true), Prop.Frog, 0.5f),
        S("held by Jaru", 1.6f, new(false, 0, true, false, false, false, false), lift: 0.3f),
        S("thrown: a bud", 1.6f, new(true, 0, false, true, false, false, false), lift: 0.6f),
    };

    // ---------------------------------------------------------------- Ipe

    private static Shot I(string name, float seconds, IpeModel.State s, Prop prop = Prop.None, float lift = 0) =>
        new(name, seconds, (m, dt) => ((IpeModel)m).Pose(dt, s), Prop: prop, Lift: lift);

    private static readonly Shot[] Ipe =
    {
        I("idle", 2.0f, new(false, 0, false, false)),
        I("run", 2.4f, new(false, 9f, false, false)),
        I("fly", 2.0f, new(true, 4f, false, false), lift: 0.4f),
        I("air dash", 1.2f, new(true, 22f, true, false), lift: 0.5f),
        I("grow a plant", 2.4f, new(false, 0, false, true), Prop.Plant),
    };

    // ---------------------------------------------------------------- Irupe

    private static Shot L(string name, float seconds, IrupeModel.State s, float lift = 0) =>
        new(name, seconds, (m, dt) => ((IrupeModel)m).Pose(dt, s), Lift: lift);

    private static readonly Shot[] Irupe =
    {
        L("idle", 2.4f, new(false, 0, false)),
        L("glide", 2.4f, new(false, 5f, false)),
        L("fly", 2.4f, new(true, 3f, false), 0.4f),
        L("shine", 3.0f, new(false, 0, true)),
    };

    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        string fairy = Array.IndexOf(args, "--fairy=small") >= 0 ? "small"
            : Array.IndexOf(args, "--fairy=swift") >= 0 ? "swift"
            : Array.IndexOf(args, "--fairy=lantern") >= 0 ? "lantern" : "heavy";
        var shots = fairy switch { "small" => Sumare, "swift" => Ipe, "lantern" => Irupe, _ => Jaru };
        Func<ToonFairyModel> create = fairy switch
        {
            "small" => () => new SumareModel(),
            "swift" => () => new IpeModel(),
            "lantern" => () => new IrupeModel(),
            _ => () => new JaruModel(),
        };

        SetUpStage(Array.IndexOf(args, "--side") >= 0);
        if (Array.IndexOf(args, "--animation") >= 0) await Animation(fairy, shots, create);
        else await Stills(fairy, shots, create);
        GetTree().Quit();
    }

    private void SetUpStage(bool side)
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
        var cam = new Camera3D { Fov = 36 };
        AddChild(cam);
        cam.Position = side ? new Vector3(-5.6f, 1.6f, 0) : new Vector3(-3.3f, 2.0f, -4.6f);
        cam.LookAt(new Vector3(0, 1.2f, 0));
    }

    private async System.Threading.Tasks.Task Stills(string fairy, Shot[] shots, Func<ToonFairyModel> create)
    {
        string dir = $"user://fairy-poses/{fairy}";
        DirAccess.MakeDirRecursiveAbsolute(dir);
        var props = new Props(this);
        const float dt = 1f / 60;
        foreach (var shot in shots)
        {
            var model = create();
            AddChild(model);
            model.Position = Vector3.Up * shot.Lift;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (shot.Throw > 0)
            {
                // a throw starts from the charged pose of the previous shot
                for (int i = 0; i < 60; i++) shots[Array.IndexOf(shots, shot) - 1].Pose(model, dt);
                shot.Start?.Invoke(model);
            }
            float seconds = shot.Throw > 0 ? 0.12f : 1.2f;
            for (float t = 0; t < seconds; t += dt) shot.Pose(model, dt);
            props.Show(shot, seconds * 0.25f);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            string name = shot.Name.Replace(' ', '-').Replace(":", "");
            GetViewport().GetTexture().GetImage().SavePng($"{dir}/{Array.IndexOf(shots, shot):00}-{name}.png");
            GD.Print($"Pose: {shot.Name}");
            model.QueueFree();
        }
        GD.Print("Poses saved to ", ProjectSettings.GlobalizePath(dir));
    }

    private async System.Threading.Tasks.Task Animation(string fairy, Shot[] shots, Func<ToonFairyModel> create)
    {
        string dir = $"user://fairy-anim/{fairy}";
        DirAccess.MakeDirRecursiveAbsolute(dir);
        var model = create();
        AddChild(model);
        var props = new Props(this);
        var label = new Label { Position = new Vector2(30, 24) };
        label.AddThemeFontSizeOverride("font_size", 40);
        label.AddThemeColorOverride("font_color", new Color("1d3a30"));
        var layer = new CanvasLayer();
        layer.AddChild(label);
        AddChild(layer);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        const float frame = 1f / 20, dt = frame / 3;
        int n = 0;
        foreach (var shot in shots)
        {
            label.Text = shot.Name;
            shot.Start?.Invoke(model);
            for (float t = 0; t < shot.Seconds; t += frame)
            {
                for (int k = 0; k < 3; k++) shot.Pose(model, dt);
                model.Position = model.Position.Lerp(Vector3.Up * shot.Lift, 0.25f);
                props.Show(shot, t);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng($"{dir}/f{n++:0000}.png");
            }
        }
        GD.Print($"Animation: {n} frames saved to ", ProjectSettings.GlobalizePath(dir));
    }

    /// <summary>Stand-ins for what the poses act on: a stone, Small, the frog, a plant Ipe grows.</summary>
    private sealed class Props
    {
        private readonly MeshInstance3D _stone, _frog, _plant;
        private readonly Node3D _small;

        public Props(Node parent)
        {
            _stone = Ball(parent, 0.4f, 0.7f, "a08a72");
            _frog = Ball(parent, 0.55f, 0.6f, "5f9c4a");
            _plant = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.08f, Height = 1 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("6aa84f") },
            };
            parent.AddChild(_plant);
            _small = GD.Load<PackedScene>("res://Assets/Models/sumare.glb").Instantiate<Node3D>();
            _small.Scale = Vector3.One * 0.8f;
            parent.AddChild(_small);
        }

        private static MeshInstance3D Ball(Node parent, float radius, float height, string color)
        {
            var m = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = radius, Height = height },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(color) },
            };
            parent.AddChild(m);
            return m;
        }

        /// <summary>Places the props for a shot, t seconds into it.</summary>
        public void Show(Shot shot, float t)
        {
            float up = shot.Charge ? Mathf.Min(1, t * 3) : 0;
            _stone.Visible = shot.Prop == Prop.Stone;
            _stone.Position = shot.Throw == 1
                ? new Vector3(0, 2.2f + 3f * t - 6f * t * t, -0.9f - 7f * t)
                : new Vector3(0, 0.75f + 1.5f * up, -0.85f + 0.5f * up);
            _small.Visible = shot.Prop == Prop.Small;
            _small.Position = shot.Throw == 2
                ? new Vector3(0, 2.3f + 3f * t - 6f * t * t, -0.4f - 7f * t)
                : new Vector3(0, 1.95f + 0.05f * up, 0.15f * up);
            _frog.Visible = shot.Prop == Prop.Frog;
            _frog.Position = new Vector3(0, 0.25f, 0);
            _plant.Visible = shot.Prop == Prop.Plant;
            float grown = Mathf.Clamp(0.3f + t, 0.3f, 1.3f);
            _plant.Scale = new Vector3(1, grown, 1);
            _plant.Position = new Vector3(0, grown / 2, -1.6f);
        }
    }
}
