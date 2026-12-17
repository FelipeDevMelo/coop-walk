using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A group checkpoint (placed at the hub and at opened shortcuts). When any fairy reaches it,
/// it becomes the respawn point for everyone, if its <see cref="Order"/> is higher than the
/// current one. Every peer detects it from replicated positions. Origin at floor level.
/// With <see cref="Triggers"/> it only counts once they are all active (the shortcut it marks is open):
/// otherwise one fairy thrown or flown past a puzzle would make the respawn carry the others across.
/// </summary>
public partial class Checkpoint : Area3D
{
    [Export] public int Order { get; set; } = 1;
    [Export] public Godot.Collections.Array<NodePath> Triggers { get; set; } = new();

    public bool Activated { get; private set; }

    private StandardMaterial3D _flame;
    private OmniLight3D _light;

    private readonly List<ITrigger> _triggers = new();

    public bool HasFairyInside => GetOverlappingBodies().Any(b => b is FairyCharacter);

    /// <summary>The shortcut it marks is open (always, without triggers).</summary>
    public bool Unlocked => _triggers.All(t => t.IsActive);

    public override void _Ready()
    {
        foreach (var path in Triggers)
        {
            if (GetNodeOrNull(path) is ITrigger trigger) _triggers.Add(trigger);
            else GD.PushWarning($"{Name}: trigger '{path}' not found or not a trigger");
        }
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(4, 3, 4) }, Position = new Vector3(0, 1.5f, 0) });

        // A small lantern post
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 1.4f, RadialSegments = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.25f, 0.18f) },
            Position = new Vector3(0, 0.7f, 0),
        });
        _flame = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.5f, 0.5f), EmissionEnabled = true, Emission = Colors.Black };
        AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.15f, Height = 0.3f, RadialSegments = 8, Rings = 4 },
            MaterialOverride = _flame,
            Position = new Vector3(0, 1.5f, 0),
        });
        _light = new OmniLight3D { LightColor = new Color(0.6f, 1f, 0.6f), OmniRange = 5f, LightEnergy = 0f, Position = new Vector3(0, 1.6f, 0) };
        AddChild(_light);
    }

    public void Activate()
    {
        if (Activated) return;
        Activated = true;
        _flame.AlbedoColor = new Color(0.6f, 1f, 0.6f);
        _flame.Emission = new Color(0.5f, 1f, 0.5f);
        _flame.EmissionEnergyMultiplier = 2f;
        _light.LightEnergy = 1.5f;
        GD.Print($"Checkpoint {Name} reached");
    }
}
