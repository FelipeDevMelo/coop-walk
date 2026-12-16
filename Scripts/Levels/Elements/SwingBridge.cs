using Godot;
using CoopWalk.Levels.Art;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A plank bridge whose near ropes snapped: it hangs down the far wall from its hinge. The frog's
/// tongue can haul its loose end up across the gap, but it swings back down when let go, unless a
/// stone rests on that end: then it locks in place for good. Origin at the hinge, the deck lies
/// along local +Z. The host moves it and replicates <see cref="Drop"/> and <see cref="Locked"/>.
/// </summary>
public partial class SwingBridge : TongueTarget, IHostSimulated, ITrigger
{
    private const float RaisePerSecond = 0.3f;
    private const float FallPerSecond = 1.4f;
    private const float Width = 4f;

    [Export] public float Length { get; set; } = 24f;

    /// <summary>How far below level the deck lies when laid across (its loose end rests lower).</summary>
    [Export] public float RestPitchDegrees { get; set; }

    /// <summary>0 = laid across the gap, 1 = hanging down the far wall.</summary>
    [Export] public float Drop { get; set; } = 1f;

    [Export] public bool Locked { get; set; }

    public bool Simulate { get; set; }
    public bool IsActive => Locked;

    public override Vector3 GrabPoint => _deck.GlobalTransform * new Vector3(0, 0.3f, Length);

    private AnimatableBody3D _deck;
    private Area3D _anchor;

    public override void _Ready()
    {
        var wood = Props.Rough(new Color("5B4433"), 0.5f);
        var rope = new StandardMaterial3D { AlbedoColor = new Color("8C7A5C"), Roughness = 1f };
        _deck = new AnimatableBody3D { SyncToPhysics = true };
        AddChild(_deck);
        _deck.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(Width, 0.5f, Length) },
            Position = new Vector3(0, -0.25f, Length / 2),
        });
        int planks = (int)(Length / 1.1f);
        for (int i = 0; i < planks; i++)
        {
            float z = (i + 0.5f) * Length / planks;
            _deck.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(Width * (i % 4 == 1 ? 0.8f : 1f), 0.35f, 0.9f) },
                MaterialOverride = wood,
                Position = new Vector3((i % 3 - 1) * 0.12f, -0.18f + i % 2 * 0.04f, z),
                Rotation = new Vector3(0, (i % 5 - 2) * 0.04f, 0),
            });
        }
        foreach (float side in new[] { -1f, 1f })
        {
            // A hand rope along each side, sagging a little on posts
            _deck.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.12f, 0.12f, Length) },
                MaterialOverride = rope,
                Position = new Vector3(side * (Width / 2 + 0.1f), 1.1f, Length / 2),
            });
            for (float z = 2; z < Length; z += 4)
                _deck.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.13f, Height = 1.3f, RadialSegments = 6 },
                    MaterialOverride = wood,
                    Position = new Vector3(side * (Width / 2 + 0.1f), 0.5f, z),
                });
            // The posts it hangs from, on the far edge
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.4f, Height = 4f, RadialSegments = 7 },
                MaterialOverride = wood,
                Position = new Vector3(side * (Width / 2 + 0.6f), 1.2f, -0.6f),
            });
        }

        // The loose end: a stone resting here holds the bridge down
        _anchor = new Area3D { Monitorable = false };
        _anchor.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(Width + 1, 2.5f, 3.5f) },
            Position = new Vector3(0, 1f, Length - 1f),
        });
        _deck.AddChild(_anchor);

        Apply();
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":Drop", ":Locked"));
    }

    public override void Step(bool pulled, float dt)
    {
        if (Locked) return;
        Drop = Mathf.MoveToward(Drop, pulled ? 0f : 1f, (pulled ? RaisePerSecond : FallPerSecond) * dt);
        if (Drop > 0.001f || !_anchor.GetOverlappingBodies().Any(b => b is HeavyObject { IsLifted: false })) return;
        Locked = true;
        GD.Print($"{Name} locked by a stone");
    }

    public override void _PhysicsProcess(double delta) => Apply();

    private void Apply()
    {
        // Falling speeds up like a real swing; rising is steady hauling
        float swing = Mathf.Lerp(RestPitchDegrees, 90f, Drop * Drop * (3 - 2 * Drop));
        _deck.Transform = new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(swing)), Vector3.Zero);
    }
}
