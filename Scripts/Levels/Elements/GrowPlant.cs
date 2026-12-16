using Godot;
using CoopWalk.Levels.Art;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// Swift's magic target: a seed that grows into a tall plant while she channels her magic at it.
/// Its leaf pad works as an elevator: a fairy standing on it is lifted as it grows. It lasts only
/// while she holds the magic, then withers. The host grows it and replicates the height. Origin at floor level.
/// Nothing is written on screen: the dormant bud glows in her gold and stirs when she comes close,
/// and it visibly sprouts leaves while it grows.
/// </summary>
public partial class GrowPlant : Node3D
{
    public const float GrowSpeed = 2f;
    private const float MinHeight = 0.15f;
    private const float SenseRadius = 12f;
    private const float LeafSpacing = 0.9f;
    private static readonly Color Gold = new("FFC933");

    [Export] public float MaxHeight { get; set; } = 5f;

    private float _height = MinHeight;
    private float _shown = MinHeight; // last height drawn, to tell growing from withering
    private BoxShape3D _stemShape;
    private CylinderMesh _stemMesh;
    private CollisionShape3D _stemShapeNode;
    private MeshInstance3D _stemMeshNode;
    private AnimatableBody3D _pad;
    private Node3D _padLeaf;
    private Node3D _sway;
    private Node3D _tag;
    private StandardMaterial3D _stemMat;
    private StandardMaterial3D _budMat;
    private OmniLight3D _glow;
    private CpuParticles3D _pollen;
    private readonly List<(Node3D Leaf, float At)> _leaves = new();
    private FairyCharacter _swift;

    [Export]
    public float Height
    {
        get => _height;
        set
        {
            _height = Mathf.Clamp(value, MinHeight, MaxHeight);
            ApplyHeight();
        }
    }

    public override void _Ready()
    {
        // Stem: solid, so the plant can't be walked through
        var stem = new StaticBody3D();
        AddChild(stem);
        _stemShape = new BoxShape3D();
        _stemShapeNode = new CollisionShape3D { Shape = _stemShape };
        stem.AddChild(_stemShapeNode);

        _sway = new Node3D();
        AddChild(_sway);
        _stemMat = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.55f, 0.25f) };
        _stemMesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.35f, RadialSegments = 7 };
        _stemMeshNode = new MeshInstance3D { Mesh = _stemMesh, MaterialOverride = _stemMat };
        _sway.AddChild(_stemMeshNode);

        var leafMat = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.66f, 0.28f), CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        for (float at = 0.7f; at < MaxHeight - 0.4f; at += LeafSpacing)
        {
            var leaf = new Node3D { Position = new Vector3(0, at, 0), Rotation = new Vector3(0, at * 2.4f, 0), Scale = Vector3.One * 0.01f };
            leaf.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = leafMat,
                Position = new Vector3(0.55f, 0.1f, 0),
                Scale = new Vector3(1.1f, 0.08f, 0.45f),
                Rotation = new Vector3(0, 0, 0.35f),
            });
            _sway.AddChild(leaf);
            _leaves.Add((leaf, at));
        }

        BuildBud();

        // Leaf pad on top: an animatable body, so fairies standing on it ride up
        _pad = new AnimatableBody3D { SyncToPhysics = true };
        AddChild(_pad);
        _pad.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.8f, 0.2f, 1.8f) } });
        _padLeaf = new Node3D();
        _pad.AddChild(_padLeaf);
        _padLeaf.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.95f, BottomRadius = 0.85f, Height = 0.2f, RadialSegments = 8 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.38f, 0.68f, 0.3f) },
        });

        _tag = WoodSign.Mark(FairyType.Swift); // her magic makes it grow
        AddChild(_tag);
        ApplyHeight();

        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Height"));
    }

    /// <summary>A mound of earth with a gold-tipped bud, its glow and the pollen it gives off.</summary>
    private void BuildBud()
    {
        AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 10, Rings = 5 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("4A3A2C"), Roughness = 1f },
            Scale = new Vector3(1.1f, 0.25f, 1.1f),
        });
        _budMat = new StandardMaterial3D { AlbedoColor = Gold, EmissionEnabled = true, Emission = Gold, EmissionEnergyMultiplier = 0.3f };
        foreach (float angle in new[] { 0f, 2.1f, 4.2f })
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.18f, Height = 0.7f, RadialSegments = 6, Rings = 3 },
                MaterialOverride = _budMat,
                Position = new Vector3(Mathf.Cos(angle) * 0.08f, 0.3f, Mathf.Sin(angle) * 0.08f),
                Rotation = new Vector3(Mathf.Sin(angle) * 0.35f, 0, -Mathf.Cos(angle) * 0.35f),
            });
        _glow = new OmniLight3D { LightColor = Gold, LightEnergy = 0, OmniRange = 4f, Position = new Vector3(0, 0.8f, 0) };
        AddChild(_glow);
        _pollen = new CpuParticles3D
        {
            Emitting = false,
            Amount = 24,
            Lifetime = 2.2f,
            Mesh = new SphereMesh
            {
                Radius = 0.04f, Height = 0.08f, RadialSegments = 4, Rings = 2,
                Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(2f, 1.6f, 0.5f) },
            },
            Position = new Vector3(0, 0.4f, 0),
            Direction = Vector3.Up,
            Spread = 35,
            InitialVelocityMin = 0.4f,
            InitialVelocityMax = 1.2f,
            Gravity = Vector3.Zero,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.5f,
        };
        AddChild(_pollen);
    }

    /// <summary>Host only.</summary>
    public void Grow(float dt) => Height += GrowSpeed * dt;

    /// <summary>Host only: shrinks back when nobody holds it.</summary>
    public void Wither(float dt)
    {
        if (_height > MinHeight) Height -= GrowSpeed * dt;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta, t = Time.GetTicksMsec() / 1000f;
        float change = (_height - _shown) / Mathf.Max(dt, 0.0001f);
        _shown = _height;
        bool growing = change > 0.1f, withering = change < -0.1f;

        // The bud senses Ipe: it glows and breathes faster the closer she is
        _swift ??= GetTree().GetNodesInGroup(FairyCharacter.Group).OfType<FairyCharacter>().FirstOrDefault(f => f.Fairy == FairyType.Swift);
        float near = _swift == null ? 0 : 1f - Mathf.Clamp(_swift.GlobalPosition.DistanceTo(GlobalPosition) / SenseRadius, 0, 1);
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * Mathf.Lerp(1.5f, 6f, near));
        _budMat.EmissionEnergyMultiplier = 0.2f + near * (0.6f + 1.6f * pulse);
        _glow.LightEnergy = Mathf.MoveToward(_glow.LightEnergy, growing ? 2.5f : near * 1.6f * pulse, 6f * dt);
        _pollen.Emitting = growing || near > 0.5f;
        _pollen.Position = new Vector3(0, growing ? _height : 0.4f, 0);

        float ratio = _height / MaxHeight;
        _sway.Rotation = new Vector3(Mathf.Sin(t * 1.3f) * 0.012f, 0, Mathf.Sin(t * 1.7f) * (growing ? 0.035f : 0.015f)) * ratio;
        foreach (var (leaf, at) in _leaves)
        {
            float target = _height > at + 0.25f ? 1f : 0.01f;
            float s = Mathf.Lerp(leaf.Scale.X, target, (target > leaf.Scale.X ? 7f : 3f) * dt);
            leaf.Scale = Vector3.One * s;
        }
        var fresh = new Color(0.3f, 0.6f, 0.25f);
        _stemMat.AlbedoColor = _stemMat.AlbedoColor.Lerp(withering ? new Color(0.45f, 0.4f, 0.2f) : fresh, 3f * dt);
        _padLeaf.Scale = new Vector3(1, 1, 1) * Mathf.Clamp(0.35f + _height / 1.2f, 0.35f, 1f);
    }

    private void ApplyHeight()
    {
        if (_pad == null) return;
        _stemShape.Size = new Vector3(0.6f, _height, 0.6f);
        _stemShapeNode.Position = new Vector3(0, _height / 2, 0);
        _stemMesh.Height = _height;
        _stemMeshNode.Position = new Vector3(0, _height / 2, 0);
        _pad.Position = new Vector3(0, _height + 0.1f, 0);
        _tag.Position = new Vector3(0, _height + 1.4f, 0);
    }
}
