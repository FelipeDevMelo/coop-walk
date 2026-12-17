using System;
using System.Globalization;
using CoopWalk.Fairies;
using CoopWalk.Levels.Art;
using Godot;

namespace CoopWalk.Debugging;

/// <summary>
/// Photo booth for the forest kit: one asset, as the dying forest has it (left) and restored (right),
/// with Jaru beside each for scale, under the hub's light. Saves user://kit-booth/&lt;asset&gt;.png and quits.
///   godot --path . res://Scripts/Debugging/KitBooth.tscn -- --asset=mushroom [--scale=3]
/// </summary>
public partial class KitBooth : Node3D
{
    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        string asset = Arg(args, "--asset=") ?? "mushroom";
        float scale = float.Parse(Arg(args, "--scale=") ?? "3", CultureInfo.InvariantCulture);

        Atmosphere.Build(this, 0.004f);
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 14, BottomRadius = 14, Height = 0.1f },
            Position = new Vector3(0, -0.05f, 0),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("7A5C40") },
        });
        var dying = new ForestKit();
        var restored = new ForestKit();
        float gap = Mathf.Max(3.5f, scale * 0.9f);
        bool prop = asset is "stone" or "jar" or "rope" or "handle" or "slab";
        if (prop) // game objects keep their own colors: the same on both sides
            foreach (float x in new[] { -gap, gap })
                Props.Place(this, asset, new Vector3(x, asset is "stone" ? scale / 2 : asset is "rope" or "handle" ? 1.2f : 0, 0),
                    Vector3.One * scale, 0.4f);
        else
        {
            dying.Place(this, asset, new Vector3(-gap, 0, 0), 0.4f, scale);
            restored.Place(this, asset, new Vector3(gap, 0, 0), 0.4f, scale);
        }
        restored.Bloom(this, 0.01);
        foreach (float x in new[] { -gap, gap })
        {
            var jaru = new FairyModel { Fairy = FairyType.Heavy, Position = new Vector3(x + scale * 0.45f + 0.8f, 0, 1.2f), Rotation = new Vector3(0, Mathf.Pi + 0.4f, 0) };
            AddChild(jaru);
        }

        var cam = new Camera3D { Fov = 40 };
        AddChild(cam);
        float h = Mathf.Max(2.2f, scale * 0.75f);
        cam.Position = new Vector3(0, h * 1.2f, gap * 2.1f + scale * 1.2f);
        cam.LookAt(new Vector3(0, h * 0.45f, 0));

        for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        DirAccess.MakeDirRecursiveAbsolute("user://kit-booth");
        string path = $"user://kit-booth/{asset}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print("Kit booth: saved ", ProjectSettings.GlobalizePath(path));
        GetTree().Quit();
    }

    private static string Arg(string[] args, string prefix) =>
        Array.Find(args, a => a.StartsWith(prefix)) is { } a ? a[prefix.Length..] : null;
}
