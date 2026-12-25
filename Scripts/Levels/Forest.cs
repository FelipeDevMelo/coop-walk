using Godot;
using System.Linq;
using CoopWalk.Camera;
using CoopWalk.Levels.Art;
using CoopWalk.Levels.Mandacaru;

namespace CoopWalk.Levels;

/// <summary>
/// The main world: the Mother Tree clearing (the hub) with Level 1, the Mandacaru, attached to its north
/// side, one continuous map with no loading. Through the root gate the trail comes out on the level's
/// overlook, which is placed level with the hub's floor. The hub's sun lights both; each camera gets the
/// sky and fog of the area it is in (the hub's soft dusk, or the Mandacaru's deep purple one).
/// </summary>
public partial class Forest : CodeLevel
{
    private const float WallHeight = 12f;
    private const float NorthWallZ = 11.5f; // the clearing is south of it, Level 1 north
    private static readonly Vector3 TreeAt = new(0, 0, 32);

    private const float DyingFog = 0.012f; // thinner than the style lab: puzzles must read from afar

    // The blight has not reached the hub yet: the Mother Tree's clearing is still green, the last refuge.
    // Restored, it only grows lusher.
    private readonly ForestKit _kit = new(new()
    {
        ["Ground"] = ("557F38", "64A043"),
        ["Foliage"] = ("6A9A42", "7DBA50"),
        ["Moss"] = ("4F7E36", "5FA043"),
        ["Path"] = ("85664A", "947352"),
        ["Seedhead"] = ("C2AE72", "E8D7A0"),
    });
    private MandacaruLevel _level1;
    private Environment _hubEnvironment;

    public override void _Ready()
    {
        DisplayName = "Mother Tree";
        Tagline = "the dying forest";

        _level1 = new MandacaruLevel
        {
            Name = "Mandacaru", Embedded = true, Position = new Vector3(0, -MandacaruLevel.HubDrop, 0),
        };
        AddChild(_level1);
        Environment = _hubEnvironment = Atmosphere.Build(this, DyingFog);

        AddChild(new Marker3D { Name = "Spawn", Position = new Vector3(0, 0.2f, 45) });
        BuildClearing();
        BuildMotherTree();
        HubDressing.Build(this, _kit, TreeAt);
        TreeHollow.Build(this, TreeAt);
        BuildWarmUp();
        BuildLobby();
        AddChild(new PlantingSpot { Name = "PlantingSpot", Position = TreeAt + new Vector3(0, 0, 6.8f) });
        // Seen on the way out through the roots and first on the way back: bare stones that wait for something
        SeedBed("CaveSeedBed", "CaveChest", new Vector3(6.5f, 0, 24.6f), "mandacaru", 1.1f);
        SeedBed("LajedoSeedBed", "LajedoChest", new Vector3(-6.5f, 0, 24.6f), "flower", 3.6f);
        SeedBed("SpringSeedBed", "SpringChest", new Vector3(11.5f, 0, 28.5f), "flower", 2.8f);
        SeedBed("FallenSeedBed", "FallenChest", new Vector3(-11.5f, 0, 28.5f), "mandacaru", 0.8f);
        RootHall.Build(this);
        RootPassage.Build(this, GetNode("HubGround").FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>().FirstOrDefault());
        base._Ready();
    }

    /// <summary>Level 1 hangs below the hub, so its pits and its valley floor are that much lower in the world.</summary>
    public override float FallLimit => base.FallLimit - MandacaruLevel.HubDrop;

    public override bool KeepsProgress => true;

    public override bool IsInHub(Vector3 position) => position.Z > NorthWallZ;
    public override bool IsInCaatinga(Vector3 position) => !IsInHub(position);

    private static readonly CameraAttributesPractical FarSight = new(); // no close-up blur out on the open land

    /// <summary>Every local camera takes the look of the area its fairy is in.</summary>
    public override void _Process(double delta)
    {
        foreach (var node in GetTree().GetNodesInGroup(CameraRig.Group))
        {
            if (node is not CameraRig { Camera: { } camera, Target: { } fairy }) continue;
            bool home = IsInHub(fairy.GlobalPosition);
            camera.Environment = home ? null : _level1.AreaEnvironment;
            camera.Attributes = home ? null : FarSight;
        }
    }

    /// <summary>The sprout is planted: the tree leafs out and the connected area blooms with it.</summary>
    public override void Restore()
    {
        _level1.Restore();
        _kit.Bloom(this, 3.0);
        Atmosphere.Bloom(this, Environment, 0.006f, 3.0);
    }

    private void SeedBed(string name, string chest, Vector3 at, string plant, float size) => AddChild(new SeedBed
    {
        Name = name, Chest = $"../Mandacaru/{chest}", Kit = _kit, Plant = plant, PlantSize = size, Position = at,
        Rotation = new Vector3(0, Mathf.Pi - at.X * 0.05f, 0),
    });

    private void BuildClearing()
    {
        // Floor and edges are invisible: HubDressing draws the ground and the ring of trees and rocks
        const float thick = 0.45f, north = 11, south = 51, wide = 20 - RootPassage.HalfWide;
        void Floor(float x, float width, float from, float to) => Solid(new Vector3(x, -thick / 2, (from + to) / 2), new BoxShape3D { Size = new Vector3(width, thick, to - from) });
        foreach (float side in new[] { -1f, 1f }) Floor(side * (RootPassage.HalfWide + wide / 2), wide, north, south);
        // Between them the way down to the root hall, under its lid
        Floor(0, RootPassage.HalfWide * 2, north, RootPassage.North);
        Floor(0, RootPassage.HalfWide * 2, RootPassage.South, south);
        foreach (float side in new[] { -1f, 1f })
            Solid(new Vector3(side * 20.5f, WallHeight / 2, 31), new BoxShape3D { Size = new Vector3(1, WallHeight, 41) });
        Solid(new Vector3(0, WallHeight / 2, 51.5f), new BoxShape3D { Size = new Vector3(42, WallHeight, 1) });

        // The north side, with the 5 m gap that leads out to Level 1 (drawn as cliffs)
        foreach (float side in new[] { -1f, 1f })
            Solid(new Vector3(side * 11.5f, WallHeight / 2, 11.5f), new BoxShape3D { Size = new Vector3(18, WallHeight, 1) });
        Sign("Mandacaru", new Vector3(0, 4.5f, 13f));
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
