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
        var body = new StaticBody3D { Name = name, Position = pos, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        // The visual sits next to the body, not in it: the navigation bake reads the collision only
        AddChild(new MeshInstance3D { Name = name + "Mesh", Position = pos, Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        AddChild(body);
    }

    /// <summary>Collision without a visual, for places where a model provides the look.</summary>
    protected void Solid(Vector3 position, Shape3D shape)
    {
        var body = new StaticBody3D { Position = position, CollisionLayer = 1 | BotNavigation.BakedBodyLayer };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = shape });
        AddChild(body);
    }

    /// <summary>A gate opened by the elements at the given paths, relative to the door ("../PlateL").</summary>
    protected void AddDoor(string name, Vector3 at, Vector3 size, params string[] triggers)
    {
        var paths = new Godot.Collections.Array<NodePath>();
        foreach (var trigger in triggers) paths.Add(new NodePath(trigger));
        AddChild(new Door { Name = name, Position = at, Size = size, Triggers = paths });
    }

    /// <summary>The gate of a 4 m deep nook to its east, which never shuts Jaru in: only she can pull its rope.</summary>
    protected void AddNookDoor(string name, Vector3 at, params string[] triggers)
    {
        var size = new Vector3(0.5f, 4, 3.5f);
        AddDoor(name, at, size, triggers);
        GetNode<Door>(name).HeavyRoom = new Aabb(new Vector3(-size.X / 2, -0.5f, -size.Z / 2), new Vector3(4, size.Y + 0.5f, size.Z));
    }

    /// <summary>The standard stone: heavy enough that only Heavy lifts it alone.</summary>
    protected void Stone(string name, Vector3 at) =>
        AddChild(new HeavyObject { Name = name, DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = at });

    protected void Sign(string text, Vector3 pos)
    {
        var sign = WoodSign.Create(text);
        sign.Position = pos;
        AddChild(sign);
    }
}
