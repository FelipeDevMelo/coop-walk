using Godot;
using System;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A standing stone with a painting on each of four sides. While Jaru hangs with all her weight on its
/// <see cref="Rope"/> it turns, and when she lets go it settles on the nearest side. Active while the
/// <see cref="Answer"/> faces its local +Z, between two horns of root. Which one that is, only a
/// <see cref="LightClue"/> tells. The host turns it and replicates it. Origin at floor level.
/// </summary>
public partial class TurningStone : StaticBody3D, IHostSimulated, ITrigger, IKept
{
    private const float SidesPerSecond = 0.75f;
    private const float Tall = 2.7f, Radius = 1.15f;

    public bool Simulate { get; set; }

    [Export] public NodePath Rope { get; set; } = "";
    /// <summary>The four paintings, the one it starts on first, in the order they come round.</summary>
    [Export] public string[] Paintings { get; set; } = { "people", "deer", "water", "cactus" };
    [Export] public string Answer { get; set; } = "water";

    /// <summary>How far it has turned, in sides.</summary>
    [Export] public float Turn { get; set; }

    private PullRope _rope;
    private Node3D _stone;

    private bool Settled => Mathf.IsEqualApprox(Turn, Mathf.Round(Turn));
    public int Side => Mathf.PosMod(Mathf.RoundToInt(Turn), 4);
    /// <summary>The right painting is in front, or will be when she lets go now.</summary>
    public bool Right => Paintings[Side] == Answer;
    public bool IsActive => Settled && Right;
    public int Kept { get => _kept; set => Turn = _kept = Mathf.PosMod(value, 4); }
    private int _kept;

    public override void _Ready()
    {
        _rope = GetNodeOrNull<PullRope>(Rope);
        if (_rope == null) GD.PushWarning($"{Name}: rope '{Rope}' not found");
        else _rope.Turns = this;
        // Pointed, so nobody stands on it
        var points = new Vector3[17];
        for (int i = 0; i < 8; i++)
        {
            var way = Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / 8) * Radius;
            (points[i], points[i + 8]) = (way, way * 0.95f + Vector3.Up * Tall);
        }
        points[16] = Vector3.Up * (Tall + 2);
        AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = points } });

        _stone = new Node3D();
        AddChild(_stone);
        const float tip = Tall + 1.6f;
        Organic.Add(_stone, Organic.Shell(tip, y => y < Tall ? Radius : Radius * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((y - Tall) / (tip - Tall), 1.6f))), 0.05f, Position.X), Organic.Paint("B98A63", "C99A70"));
        for (int i = 0; i < 4; i++)
        {
            float yaw = i * Mathf.Pi / 2;
            RockArt.Paint(_stone, Paintings[i], Vector3.Back.Rotated(Vector3.Up, yaw) * (Radius + 0.12f) + Vector3.Up * 1.65f, yaw, 1.7f, RockArt.Ochre);
        }
        var bark = Organic.Bark();
        foreach (float side in new[] { -1f, 1f })
            Organic.Add(this, Organic.Limb(new Vector3[] { new(side * 1.9f, -0.2f, 0.7f), new(side * 1.65f, 0.7f, 1.35f), new(side * 1.45f, 1.7f, 1.5f), new(side * 1.05f, 2.8f, 1.5f) }, 0.26f, 0.05f, side), bark);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Turn"));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Simulate) return;
        float step = SidesPerSecond * (float)delta;
        if (_rope is { Pull: >= 0.97f }) Turn += step;
        else if (!Settled) Turn = Mathf.MoveToward(Turn, Mathf.Round(Turn), step);
        else if (_kept != Side)
        {
            _kept = Side;
            Turn = Side; // the same way round, but it never grows without end
            GD.Print($"{Name} shows {Paintings[Side]}");
        }
    }

    public override void _Process(double delta) =>
        _stone.Rotation = new Vector3(0, Mathf.LerpAngle(_stone.Rotation.Y, -Turn * Mathf.Pi / 2, 1 - Mathf.Exp(-12 * (float)delta)), 0);
}
