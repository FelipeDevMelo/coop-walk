using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels;

/// <summary>Base for the test levels built in code: lighting, solid blocks and hint signs.</summary>
public partial class CodeLevel : Level
{
    protected void BuildSky()
    {
        Environment = new Environment
        {
            BackgroundMode = Environment.BGMode.Color,
            BackgroundColor = new Color(0.53f, 0.75f, 0.92f),
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White,
            AmbientLightEnergy = 0.4f,
        };
        AddChild(new WorldEnvironment { Environment = Environment });
        AddChild(new DirectionalLight3D { Name = "Sun", RotationDegrees = new Vector3(-55, 35, 0), ShadowEnabled = true });
    }

    protected void Box(string name, Vector3 pos, Vector3 size, Material material)
    {
        var body = new StaticBody3D { Name = name, Position = pos };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        // The visual sits next to the body, not in it: the navigation bake reads the collision only
        AddChild(new MeshInstance3D { Name = name + "Mesh", Position = pos, Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        AddChild(body);
    }

    /// <summary>Collision without a visual, for places where a model provides the look.</summary>
    protected void Solid(Vector3 position, Shape3D shape)
    {
        var body = new StaticBody3D { Position = position };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = shape });
        AddChild(body);
    }

    protected void Sign(string text, Vector3 pos)
    {
        var sign = WoodSign.Create(text);
        sign.Position = pos;
        AddChild(sign);
    }
}
