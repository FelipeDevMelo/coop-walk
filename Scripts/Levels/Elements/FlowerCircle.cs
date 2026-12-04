using Godot;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// The hub's diegetic lobby: a ring of flowers that becomes active once every player (bots do not
/// count) has stood in it for a few seconds. One petal per player in the session, lit while that many
/// are inside. Like the pressure plate, every peer computes it from replicated positions; only the
/// door it triggers is decided by the host. Origin at floor level.
/// </summary>
public partial class FlowerCircle : Area3D, ITrigger
{
    private const float HoldSeconds = 3f;

    [Export] public float Radius { get; set; } = 3f;

    public bool IsActive => _held >= HoldSeconds;

    private readonly StandardMaterial3D[] _petals = new StandardMaterial3D[Game.MaxPlayers];
    private readonly MeshInstance3D[] _petalMeshes = new MeshInstance3D[Game.MaxPlayers];
    private Label3D _sign;
    private float _held;

    public override void _Ready()
    {
        AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D { Radius = Radius, Height = 2f },
            Position = new Vector3(0, 1, 0),
        });
        AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = Radius - 0.15f, OuterRadius = Radius },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.55f, 0.3f) },
            Position = new Vector3(0, 0.05f, 0),
        });

        for (int i = 0; i < _petals.Length; i++)
        {
            float angle = Mathf.Tau * i / _petals.Length + Mathf.Pi / 4;
            _petals[i] = new StandardMaterial3D { Emission = new Color(0.9f, 0.5f, 0.2f) };
            _petalMeshes[i] = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.45f, Height = 0.3f },
                MaterialOverride = _petals[i],
                Position = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Radius + Vector3.Up * 0.2f,
            };
            AddChild(_petalMeshes[i]);
        }

        _sign = WorldLabels.Sign("");
        _sign.Position = new Vector3(0, 3f, 0);
        AddChild(_sign);
    }

    public override void _PhysicsProcess(double delta)
    {
        int players = GetTree().GetNodesInGroup(FairyCharacter.Group).OfType<FairyCharacter>().Count(f => !f.IsBot);
        int inside = GetOverlappingBodies().OfType<FairyCharacter>().Count(f => !f.IsBot);
        _held = players > 0 && inside >= players ? Mathf.Min(_held + (float)delta, HoldSeconds) : 0f;

        for (int i = 0; i < _petals.Length; i++)
        {
            _petalMeshes[i].Visible = i < players;
            bool lit = i < inside;
            _petals[i].AlbedoColor = lit ? new Color(1f, 0.75f, 0.3f) : new Color(0.5f, 0.3f, 0.35f);
            _petals[i].EmissionEnabled = lit;
        }
        _sign.Text = IsActive ? "The way is open" : $"Gather here to open the way\n{inside} of {players}";
    }
}
