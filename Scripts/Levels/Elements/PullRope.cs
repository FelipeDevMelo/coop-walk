using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A hanging rope only the Heavy fairy can pull: her weight drags the handle down, and it creeps
/// back up when she lets go. Active (for doors) while at least half way down, which leaves a short
/// grace period after she drops. Origin on the floor below the handle. The host moves it and
/// replicates <see cref="Pull"/>.
/// </summary>
public partial class PullRope : Node3D, ITrigger
{
    public const string Group = "pull_ropes";
    private const float PullSpeed = 1.5f; // metres per second
    private const float RiseSpeed = 0.35f;
    private const float ActiveFraction = 0.5f;

    /// <summary>Handle height at rest.</summary>
    [Export] public float Height { get; set; } = 3.8f;
    /// <summary>How far the handle travels down.</summary>
    [Export] public float Travel { get; set; } = 1.4f;

    /// <summary>0 = at rest, 1 = fully pulled down.</summary>
    [Export] public float Pull { get; set; }

    public bool IsActive => Pull >= ActiveFraction;
    public float HandleY => GlobalPosition.Y + Height - Pull * Travel;

    private MeshInstance3D _handle;
    private MeshInstance3D _cord;

    public override void _Ready()
    {
        AddToGroup(Group);
        var fiber = new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.55f, 0.3f) };
        _cord = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 1f },
            MaterialOverride = fiber,
        };
        AddChild(_cord);
        _handle = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.18f, OuterRadius = 0.3f }, MaterialOverride = fiber };
        AddChild(_handle);
        var sign = WorldLabels.Sign("heavy pull", 32);
        sign.Position = new Vector3(0, Height + 0.7f, 0);
        AddChild(sign);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":Pull"));
    }

    /// <summary>Host: one simulation step.</summary>
    public void Step(bool hung, float dt) =>
        Pull = Mathf.MoveToward(Pull, hung ? 1f : 0f, (hung ? PullSpeed : RiseSpeed) / Travel * dt);

    public override void _Process(double delta)
    {
        float y = Height - Pull * Travel;
        float top = Height + 0.5f;
        _handle.Position = new Vector3(0, y, 0);
        _cord.Position = new Vector3(0, (y + top) / 2, 0);
        _cord.Scale = new Vector3(1, top - y, 1);
    }
}
