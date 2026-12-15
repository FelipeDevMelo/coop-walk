using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels;

/// <summary>
/// The main world: the Mother Tree clearing (the hub) with the Caatinga attached to its north side,
/// one continuous map with no loading. The Caatinga scene is instanced at the origin and its closed
/// back wall is removed to make the entrance; its sky and light serve the whole forest.
/// </summary>
public partial class Forest : CodeLevel
{
    private const float WallHeight = 12f;
    private const float NorthWallZ = 11.5f; // the clearing is south of it, the Caatinga north
    private static readonly Vector3 TreeAt = new(0, 0, 32);

    private const float DyingFog = 0.012f; // thinner than the style lab: puzzles must read from afar

    private readonly ForestKit _kit = new();
    private Level _caatinga;

    public override void _Ready()
    {
        DisplayName = "Mother Tree";
        Tagline = "the dying forest";

        _caatinga = GD.Load<PackedScene>("res://Levels/Caatinga.tscn").Instantiate<Level>();
        _caatinga.GetNode("Geometry/WallBack").Free();
        // The whole forest shares one sky and sun, the hub's
        _caatinga.GetNode("WorldEnvironment").Free();
        _caatinga.GetNode("Sun").Free();
        AddChild(_caatinga);
        Environment = Atmosphere.Build(this, DyingFog);

        AddChild(new Marker3D { Name = "Spawn", Position = new Vector3(0, 0.2f, 45) });
        BuildClearing();
        BuildMotherTree();
        HubDressing.Build(this, _kit, TreeAt);
        BuildWarmUp();
        BuildLobby();
        BuildShortcut();
        AddChild(new PlantingSpot { Name = "PlantingSpot", Position = TreeAt + new Vector3(0, 0, 6.8f) });
        base._Ready();
    }

    public override bool IsInHub(Vector3 position) => position.Z > NorthWallZ;
    public override bool IsInCaatinga(Vector3 position) => !IsInHub(position);

    /// <summary>The sprout is planted: the tree leafs out and the connected area blooms with it.</summary>
    public override void Restore()
    {
        _caatinga.Restore();
        _kit.Bloom(this, 3.0);
        Atmosphere.Bloom(this, Environment, 0.006f, 3.0);
    }

    private void BuildClearing()
    {
        // Floor and edges are invisible: HubDressing draws the ground and the ring of trees and rocks
        Solid(new Vector3(0, -0.5f, 31), new BoxShape3D { Size = new Vector3(40, 1, 40) });
        foreach (float side in new[] { -1f, 1f })
            Solid(new Vector3(side * 20.5f, WallHeight / 2, 31), new BoxShape3D { Size = new Vector3(1, WallHeight, 41) });
        Solid(new Vector3(0, WallHeight / 2, 51.5f), new BoxShape3D { Size = new Vector3(42, WallHeight, 1) });

        // The north side, with the 5 m gap that leads into the Caatinga (drawn as cliffs)
        foreach (float side in new[] { -1f, 1f })
            Solid(new Vector3(side * 11.5f, WallHeight / 2, 11.5f), new BoxShape3D { Size = new Vector3(18, WallHeight, 1) });
        Sign("Caatinga", new Vector3(0, 4.5f, 13f));
    }

    /// <summary>The lobby is part of the world: roots close the way north until every player has gathered
    /// in the flower circle, so friends have time to join and pick a fairy.</summary>
    private void BuildLobby()
    {
        AddChild(new FlowerCircle { Name = "GatherCircle", Position = new Vector3(0, 0, 17) });
        Standing("Gather in the ring of flowers\nto wake the roots", new Vector3(5.5f, 1.7f, 18));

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

        Standing("Aim at a free fairy to swap into her\nF2 / Back: invite friends", new Vector3(-6, 1.7f, 41));
    }

    /// <summary>Optional practice for Heavy: a rope that holds a nook open for a friend, and a jar to throw at.</summary>
    private void BuildWarmUp()
    {
        var wall = Props.Rough(new Color(0.42f, 0.38f, 0.36f), 0.3f);
        var at = new Vector3(14, 0, 40);
        Box("NookNorth", at + new Vector3(2, 2, -2), new Vector3(4, 4, 0.5f), wall);
        Box("NookSouth", at + new Vector3(2, 2, 2), new Vector3(4, 4, 0.5f), wall);
        Box("NookBack", at + new Vector3(4, 2, 0), new Vector3(0.5f, 4, 4.5f), wall);
        Box("NookRoof", at + new Vector3(2, 4.2f, 0), new Vector3(4.5f, 0.4f, 4.5f), wall);
        AddChild(new PullRope { Name = "NookRope", Position = new Vector3(9, 0, 40) });
        AddDoor("NookGate", at, new Vector3(0.5f, 4, 3.5f), "../NookRope");
        // Boulders heaped on and around it, so the nook reads as a small grotto
        _kit.Place(this, "rock", at + new Vector3(2, 4.1f, 0), 0.6f, 2.3f);
        _kit.Place(this, "rock", at + new Vector3(4.7f, 0, -1.2f), 2.1f, 2.4f);
        _kit.Place(this, "rock", at + new Vector3(4.6f, 0, 1.8f), 4f, 1.8f);
        _kit.Place(this, "moss", at + new Vector3(2, 4.6f, 0), 1f, 6f);
        AddChild(new LightChest { Name = "NookChest", Position = at + new Vector3(2.5f, 0, 0) });
        Standing("Jaru holds the rope,\na friend looks inside", new Vector3(10, 1.7f, 36.5f));

        Stone("HubStone", new Vector3(-12, 0.6f, 42));
        AddChild(new Jar { Name = "HubJar", Position = new Vector3(-12, 0, 32) });
        Standing("Jaru: charge a throw at the jar", new Vector3(-9, 1.7f, 37));
    }

    /// <summary>
    /// The way home from the end of the Caatinga: a side gully behind its east wall, from the sprout
    /// arena down to the entrance. Its two gates have no triggers, so they open only when the sprout
    /// is collected (every door is latched open then). Greybox, to be reshaped with the area.
    /// </summary>
    private void BuildShortcut()
    {
        const float wallX = 8.5f, x = 11f, width = 4f, high = 3.5f;
        const float arenaZ = -78f, rampTop = -16f, rampFoot = -2f, exitZ = 4f, end = 7f;
        var rock = Props.Rough(new Color(0.55f, 0.38f, 0.26f), 0.3f);

        // The two openings are cut out of the wall itself
        var wall = _caatinga.GetNode<CsgBox3D>("Geometry/WallRight");
        foreach (var (z, floor) in new[] { (arenaZ, high), (exitZ, 0f) })
            wall.AddChild(new CsgBox3D
            {
                Operation = CsgShape3D.OperationEnum.Subtraction,
                Size = new Vector3(1.2f, 5f, width),
                Position = new Vector3(wallX, floor + 2.5f, z) - wall.Position,
                Material = wall.Material,
            });

        float start = arenaZ - width / 2;
        Box("GullyHigh", new Vector3(x, high - 0.5f, (start + rampTop) / 2), new Vector3(width, 1, rampTop - start), rock);
        Box("GullyLow", new Vector3(x, -0.5f, (rampFoot + end) / 2), new Vector3(width, 1, end - rampFoot), rock);
        Ramp("GullyRamp", new Vector3(x, high, rampTop), new Vector3(x, 0, rampFoot), width, rock);
        float outer = x + width / 2 + 0.5f;
        Box("GullyWall", new Vector3(outer, 5, (start + end) / 2), new Vector3(1, 14, end - start + 2), rock);
        foreach (var (name, z) in new[] { ("GullyNorthEnd", start - 0.5f), ("GullySouthEnd", end + 0.5f) })
            Box(name, new Vector3(x, 5, z), new Vector3(width, 14, 1), rock);

        var gate = new Vector3(0.5f, 5, width);
        AddChild(new Door { Name = "ShortcutGate", Position = new Vector3(wallX, high, arenaZ), Size = gate });
        AddChild(new Door { Name = "ShortcutExit", Position = new Vector3(wallX, 0, exitZ), Size = gate });
    }

    /// <summary>
    /// A slope between two floor heights. Left out of the bot map on purpose: otherwise bots would
    /// plan their way to the arena through the gully while its gates are still shut.
    /// </summary>
    private void Ramp(string name, Vector3 top, Vector3 foot, float width, Material material)
    {
        var along = foot - top;
        var size = new Vector3(width, 0.6f, along.Length());
        var tilt = Basis.LookingAt(along.Normalized(), Vector3.Up);
        var at = (top + foot) / 2 - tilt.Y * size.Y / 2;
        var body = new StaticBody3D { Name = name, Transform = new Transform3D(tilt, at) };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        AddChild(body);
    }

    /// <summary>A board on two posts reaching the ground.</summary>
    private void Standing(string text, Vector3 at)
    {
        var sign = WoodSign.Create(text, at.Y);
        sign.Position = at;
        AddChild(sign);
    }

    /// <summary>The trunk's collision for the bot map; the model (with its roots) comes with the dressing.</summary>
    private void BuildMotherTree()
    {
        Solid(TreeAt + new Vector3(0, 7, 0), new CylinderShape3D { Radius = 4.2f, Height = 14f });
        Standing("Mother Tree", TreeAt + new Vector3(5f, 1.5f, 8.5f));
    }
}
