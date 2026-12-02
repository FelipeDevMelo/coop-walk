using Godot;

namespace CoopWalk.Levels;

/// <summary>
/// The original prototype playground, built in code: a two-plate door, one station per
/// flower magic, a tunnel only Small fits through and ledges that show flight ceilings.
/// Useful for testing mechanics in isolation; real levels are editor scenes.
/// </summary>
public partial class TestCourse : Level
{
    public override void _Ready()
    {
        DisplayName = "Test course";

        Environment = new Environment
        {
            BackgroundMode = Environment.BGMode.Color,
            BackgroundColor = new Color(0.53f, 0.75f, 0.92f),
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White,
            AmbientLightEnergy = 0.4f,
        };
        AddChild(new WorldEnvironment { Environment = Environment });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55, 35, 0), ShadowEnabled = true });
        AddChild(new Marker3D { Name = "Spawn", Position = new Vector3(0, 0.2f, 8) });

        // 40x40 floor and a wall with a 4 m gap for the door
        GroundMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.65f, 0.4f) };
        Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), GroundMaterial);
        var wall = new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.65f, 0.6f) };
        Box("WallL", new Vector3(-11, 2, -12), new Vector3(18, 4, 0.5f), wall);
        Box("WallR", new Vector3(11, 2, -12), new Vector3(18, 4, 0.5f), wall);

        // Two widely separated plates open the door (fairies, stones or parked bots can hold them)
        AddChild(new PressurePlate { Name = "PlateL", Position = new Vector3(-8, 0, 0) });
        AddChild(new PressurePlate { Name = "PlateR", Position = new Vector3(8, 0, 0) });
        AddChild(new Door
        {
            Name = "Door",
            Position = new Vector3(0, 0, -12),
            Size = new Vector3(4, 4, 0.5f),
            Triggers = new Godot.Collections.Array<NodePath> { new NodePath("../PlateL"), new NodePath("../PlateR") },
        });
        AddChild(new Sprout { Name = "Sprout", Position = new Vector3(0, 0, -17) });

        // Flight test course
        var test = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.45f, 0.55f) };
        Box("TunnelRoof", new Vector3(-15, 1.55f, 4), new Vector3(3, 0.5f, 6), test);
        Box("TunnelWallL", new Vector3(-16.75f, 0.65f, 4), new Vector3(0.5f, 1.3f, 6), test);
        Box("TunnelWallR", new Vector3(-13.25f, 0.65f, 4), new Vector3(0.5f, 1.3f, 6), test);
        Box("LedgeLow", new Vector3(15, 1.5f, 6), new Vector3(4, 3, 4), test);
        Box("LedgeHigh", new Vector3(15, 3f, 0), new Vector3(4, 6, 4), test);
        Sign("Small only", new Vector3(-15, 2.6f, 7.5f));
        Sign("3 m ledge", new Vector3(15, 3.8f, 8.5f));
        Sign("6 m ledge", new Vector3(15, 6.8f, 0));

        // Heavy: stones (weight 3) and a boulder (weight 4, Heavy plus one helper)
        AddChild(new HeavyObject { Name = "StoneA", DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = new Vector3(-3, 0.6f, 6) });
        AddChild(new HeavyObject { Name = "StoneB", DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = new Vector3(5, 0.6f, 3) });
        AddChild(new HeavyObject { Name = "Boulder", DisplayName = "Boulder", Weight = 4, Size = 1.8f, Position = new Vector3(0, 0.9f, 2) });

        // Small: a caged flower only her swarm can reach
        var cage = new StandardMaterial3D { AlbedoColor = new Color(0.4f, 0.35f, 0.3f) };
        var c = new Vector3(-6, 0, -6);
        Box("CageN", c + new Vector3(0, 1.25f, -1.4f), new Vector3(3, 2.5f, 0.2f), cage);
        Box("CageS", c + new Vector3(0, 1.25f, 1.4f), new Vector3(3, 2.5f, 0.2f), cage);
        Box("CageW", c + new Vector3(-1.4f, 1.25f, 0), new Vector3(0.2f, 2.5f, 3), cage);
        Box("CageE", c + new Vector3(1.4f, 1.25f, 0), new Vector3(0.2f, 2.5f, 3), cage);
        Box("CageRoof", c + new Vector3(0, 2.6f, 0), new Vector3(3, 0.2f, 3), cage);
        AddChild(new FlowerSwitch { Name = "CagedFlower", Position = c + new Vector3(0, 0.6f, 0) });

        // Swift: a seed next to the 6 m ledge; it lifts whoever stands on it
        AddChild(new GrowPlant { Name = "SeedA", Position = new Vector3(18.5f, 0, 0) });

        // Lantern: a hidden staircase up to the 6 m ledge
        var steps = new[] { new Vector3(7, 1.4f, 4), new Vector3(8.5f, 2.8f, 3), new Vector3(10, 4.2f, 2), new Vector3(11.6f, 5.6f, 1) };
        for (int i = 0; i < steps.Length; i++)
            AddChild(new HiddenPlatform { Name = $"HiddenStep{i}", Position = steps[i] });
        Sign("Lantern: hidden path", new Vector3(7, 2.4f, 5));
    }

    private void Box(string name, Vector3 pos, Vector3 size, Material material)
    {
        var body = new StaticBody3D { Name = name, Position = pos };
        body.AddToGroup(BotNavigation.GeometryGroup);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        // The visual sits next to the body, not in it: the navigation bake reads the collision only
        AddChild(new MeshInstance3D { Name = name + "Mesh", Position = pos, Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        AddChild(body);
    }

    private void Sign(string text, Vector3 pos)
    {
        var sign = WorldLabels.Sign(text);
        sign.Position = pos;
        AddChild(sign);
    }
}
