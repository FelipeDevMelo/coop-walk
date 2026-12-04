using Godot;

namespace CoopWalk.Levels;

/// <summary>
/// The main world: the Mother Tree clearing (the hub) with the Caatinga attached to its north side,
/// one continuous map with no loading. The Caatinga scene is instanced at the origin and its closed
/// back wall is removed to make the entrance; its sky and light serve the whole forest.
/// </summary>
public partial class Forest : CodeLevel
{
    private const float WallHeight = 12f;
    private static readonly Vector3 TreeAt = new(0, 0, 32);

    private StandardMaterial3D _leaves;
    private Level _caatinga;

    public override void _Ready()
    {
        DisplayName = "Mother Tree";
        Tagline = "the dying forest";

        _caatinga = GD.Load<PackedScene>("res://Levels/Caatinga.tscn").Instantiate<Level>();
        _caatinga.GetNode("Geometry/WallBack").Free();
        AddChild(_caatinga);
        Environment = _caatinga.Environment;

        AddChild(new Marker3D { Name = "Spawn", Position = new Vector3(0, 0.2f, 45) });
        BuildClearing();
        BuildMotherTree();
        BuildWarmUp();
        BuildLobby();
        AddChild(new PlantingSpot { Name = "PlantingSpot", Position = TreeAt + new Vector3(0, 0, 5.5f) });
        base._Ready();
    }

    /// <summary>The sprout is planted: the tree leafs out and the connected area blooms with it.</summary>
    public override void Restore()
    {
        _caatinga.Restore();
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(GroundMaterial, "albedo_color", RestoredGround, 3.0);
        tween.TweenProperty(_leaves, "albedo_color", new Color(0.3f, 0.72f, 0.34f), 3.0);
    }

    private void BuildClearing()
    {
        GroundMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.56f, 0.47f, 0.34f) };
        var wall = new StandardMaterial3D { AlbedoColor = new Color(0.4f, 0.33f, 0.27f) };
        Box("HubFloor", new Vector3(0, -0.5f, 31), new Vector3(40, 1, 40), GroundMaterial);
        Box("HubWallWest", new Vector3(-20.5f, WallHeight / 2, 31), new Vector3(1, WallHeight, 41), wall);
        Box("HubWallEast", new Vector3(20.5f, WallHeight / 2, 31), new Vector3(1, WallHeight, 41), wall);
        Box("HubWallSouth", new Vector3(0, WallHeight / 2, 51.5f), new Vector3(42, WallHeight, 1), wall);

        // The north side, with the 5 m gap that leads into the Caatinga
        foreach (float side in new[] { -1f, 1f })
            Box(side < 0 ? "EntranceWallWest" : "EntranceWallEast",
                new Vector3(side * 11.5f, WallHeight / 2, 11.5f), new Vector3(18, WallHeight, 1), wall);
        Sign("Caatinga", new Vector3(0, 4.5f, 12.5f));
    }

    /// <summary>The lobby is part of the world: roots close the way north until every player has gathered
    /// in the flower circle, so friends have time to join and pick a fairy.</summary>
    private void BuildLobby()
    {
        AddChild(new FlowerCircle { Name = "GatherCircle", Position = new Vector3(0, 0, 17) });

        var roots = new Door
        {
            Name = "RootGate",
            Position = new Vector3(0, 0, 11.5f),
            Size = new Vector3(5, WallHeight, 0.6f),
            Color = new Color(0.24f, 0.17f, 0.11f),
            StaysOpen = true,
            Triggers = new Godot.Collections.Array<NodePath> { new NodePath("../GatherCircle") },
        };
        AddChild(roots);
        var bark = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.26f, 0.16f) };
        for (int i = 0; i < 6; i++)
            roots.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.3f, Height = 5f, RadialSegments = 6 },
                MaterialOverride = bark,
                Position = new Vector3(i * 0.9f - 2.25f, 2.2f, 0.4f),
                RotationDegrees = new Vector3(0, 0, i % 2 == 0 ? 18 : -22),
            });

        Sign("Aim at a free fairy to swap into her\nF2 / Back: invite friends", new Vector3(-6, 3, 42));
    }

    /// <summary>Optional practice for Heavy: a rope that holds a nook open for a friend, and a jar to throw at.</summary>
    private void BuildWarmUp()
    {
        var wall = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.45f, 0.35f) };
        var at = new Vector3(14, 0, 40);
        Box("NookNorth", at + new Vector3(2, 2, -2), new Vector3(4, 4, 0.5f), wall);
        Box("NookSouth", at + new Vector3(2, 2, 2), new Vector3(4, 4, 0.5f), wall);
        Box("NookBack", at + new Vector3(4, 2, 0), new Vector3(0.5f, 4, 4.5f), wall);
        Box("NookRoof", at + new Vector3(2, 4.2f, 0), new Vector3(4.5f, 0.4f, 4.5f), wall);
        AddChild(new PullRope { Name = "NookRope", Position = new Vector3(9, 0, 40) });
        AddChild(new Door
        {
            Name = "NookGate",
            Position = at,
            Size = new Vector3(0.5f, 4, 3.5f),
            Triggers = new Godot.Collections.Array<NodePath> { new NodePath("../NookRope") },
        });
        AddChild(new LightChest { Name = "NookChest", Position = at + new Vector3(2.5f, 0, 0) });
        Sign("Jaru holds the rope,\na friend looks inside", new Vector3(11, 5.5f, 40));

        AddChild(new HeavyObject { Name = "HubStone", DisplayName = "Stone", Weight = 3, Size = 1.2f, Position = new Vector3(-12, 0.6f, 42) });
        AddChild(new Jar { Name = "HubJar", Position = new Vector3(-12, 0, 32) });
        Sign("Jaru: charge a throw at the jar", new Vector3(-12, 3, 37));
    }

    private void BuildMotherTree()
    {
        var bark = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.21f, 0.15f) };
        _leaves = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.36f, 0.24f) };

        var trunk = new StaticBody3D { Name = "Trunk", Position = TreeAt + new Vector3(0, 7, 0) };
        trunk.AddToGroup(BotNavigation.GeometryGroup);
        trunk.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 3f, Height = 14f } });
        AddChild(trunk);
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 3.2f, Height = 14f, RadialSegments = 10 },
            MaterialOverride = bark,
            Position = trunk.Position,
        });

        var crown = new[] { new Vector3(0, 17, 0), new Vector3(-5, 14.5f, 1), new Vector3(5, 15, -1), new Vector3(1, 15, 5), new Vector3(-1, 14, -5) };
        foreach (var at in crown)
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 4f, Height = 6f, RadialSegments = 8, Rings = 5 },
                MaterialOverride = _leaves,
                Position = TreeAt + at,
            });
        Sign("Mother Tree", TreeAt + new Vector3(0, 6, 4));
    }
}
