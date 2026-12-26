using Godot;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// Something the frog's tongue can catch and pull while Small rides it (a broken bridge, a gourd).
/// Every one carries a pink knot, Sumare's colour: that is how players learn what the tongue can
/// catch, and the knot lights up while she aims at it. <see cref="MagicSystem"/> steps them on the host.
/// </summary>
public abstract partial class TongueTarget : Node3D
{
    public const string Group = "tongue_targets";
    /// <summary>How far the tongue reaches.</summary>
    public const float Range = 30f;
    private static readonly Color Pink = new("F08CC8");

    /// <summary>Where the tongue sticks, in world space.</summary>
    public abstract Vector3 GrabPoint { get; }

    /// <summary>Whether a tongue landing at this world point catches it.</summary>
    public abstract bool Catches(Vector3 point);

    /// <summary>It is no longer there to hold (it broke), so the tongue lets go.</summary>
    public virtual bool Gone => false;

    /// <summary>Host only, every physics frame: stuck to it, and reeling in.</summary>
    public abstract void Step(bool held, bool reeling, float dt);

    private StandardMaterial3D _knot;

    public override void _EnterTree() => AddToGroup(Group);

    /// <summary>The target a tongue landing at <paramref name="point"/> catches, if any.</summary>
    public static TongueTarget Catching(Node from, Vector3 point) =>
        from.GetTree().GetNodesInGroup(Group).OfType<TongueTarget>().FirstOrDefault(t => !t.Gone && t.Catches(point));

    /// <summary>Local only, every frame: whether the riding player's crosshair is on it.</summary>
    public void SetAimed(bool aimed)
    {
        if (_knot == null) return;
        float t = Time.GetTicksMsec() / 1000f;
        _knot.EmissionEnergyMultiplier = aimed ? 2.5f + Mathf.Sin(t * 10f) : 0.5f;
    }

    /// <summary>Puts the pink knot on the part the tongue catches.</summary>
    protected void AddKnot(Node3D parent, Vector3 at, float size = 1f)
    {
        _knot ??= new StandardMaterial3D { AlbedoColor = Pink, EmissionEnabled = true, Emission = Pink, EmissionEnergyMultiplier = 0.5f };
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.22f * size, OuterRadius = 0.36f * size, Rings = 10, RingSegments = 6 },
            MaterialOverride = _knot,
            Position = at,
            Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
        });
    }
}
