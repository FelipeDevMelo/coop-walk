using CoopWalk.Levels.Art;
using Godot;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A hazard drawn to the Lantern fairy's light: while she shines nearby it flies at her, and a
/// fairy it touches goes back to the checkpoint. In the dark it returns to its nest.
/// The host moves it and replicates the position.
/// </summary>
public partial class LightMoth : Node3D
{
    private const float Attraction = 12f;
    private const float Reach = 0.9f;

    [Export] public float Speed { get; set; } = 3.5f;
    /// <summary>It never chases a light farther than this from its nest: the walls of its cave.</summary>
    [Export] public float Den { get; set; } = 1000f;

    /// <summary>Nor one higher than this over its nest: the cave's roof.</summary>
    [Export] public float Roof { get; set; } = 1000f;

    /// <summary>A <see cref="NightFlower"/> it lives for: it only flies to that, by her light, and harms nobody.</summary>
    [Export] public NodePath Flower { get; set; } = "";

    private Vector3 _home;
    private NightFlower _flower;
    private MothModel _model;
    private Vector3 _seen, _velocity, _hover;

    public override void _Ready()
    {
        _home = Position;
        _flower = GetNodeOrNull<NightFlower>(Flower);
        _model = new MothModel(_flower != null);
        AddChild(_model);
        _seen = GlobalPosition;
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.Always, ":position"));
    }

    private Vector3 Bloom => _flower.GlobalPosition + Vector3.Up * 0.6f;

    /// <summary>Every peer: the model follows from how it is seen to move, so nothing else is replicated.</summary>
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (dt <= 0) return;
        var moved = GlobalPosition - _seen;
        _seen = GlobalPosition;
        // Back at its nest at once after a catch: that is no flight
        _velocity = moved.Length() > 1.5f ? Vector3.Zero : _velocity.Lerp(moved / dt, 1 - Mathf.Exp(-8 * dt));

        float speed = _velocity.Length();
        var nest = GetParent<Node3D>().ToGlobal(_home);
        bool hunting = _flower == null && speed > 0.3f && _velocity.Dot(GlobalPosition - nest) > 0;
        bool drinking = _flower is { Calls: true } && GlobalPosition.DistanceTo(Bloom) < 0.15f;

        var way = _velocity with { Y = 0 };
        float yaw = _model.Rotation.Y;
        if (way.Length() > 0.25f) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(-way.X, -way.Z), 1 - Mathf.Exp(-6 * dt));
        else if (!drinking) yaw += 0.35f * dt;                        // at its nest it circles, looking about
        _model.Rotation = _model.Rotation with { Y = yaw };
        _model.Pose(dt, new MothModel.State(speed, hunting, drinking));

        // It comes down to the flower from above, and hovers there with only its tongue in the nectar
        var hover = _flower == null ? Vector3.Zero
            : -MothModel.TongueTip.Rotated(Vector3.Up, yaw) * Mathf.SmoothStep(3f, 1f, GlobalPosition.DistanceTo(Bloom));
        _hover = _hover.Lerp(hover, 1 - Mathf.Exp(-6 * dt));
        _model.Position = _hover + Vector3.Up * _model.Bob;
    }

    /// <summary>Host only. Returns true when it just caught the light's owner.</summary>
    public bool Hunt(Vector3 light, bool shining, float dt)
    {
        var nest = GetParent<Node3D>().ToGlobal(_home);
        if (_flower != null)
        {
            var bloom = Bloom;
            bool calls = _flower.Calls && shining && bloom.DistanceTo(light) < NightFlower.LightReach;
            GlobalPosition = GlobalPosition.MoveToward(calls ? bloom : nest, Speed * dt);
            if (calls && GlobalPosition.IsEqualApprox(bloom)) _flower.Sip(dt);
            return false;
        }
        bool drawn = shining && GlobalPosition.DistanceTo(light) < Attraction && nest.DistanceTo(light) < Den && light.Y - nest.Y < Roof;
        var target = drawn ? light : nest;
        GlobalPosition = GlobalPosition.MoveToward(target, Speed * dt);
        if (!drawn || GlobalPosition.DistanceTo(light) > Reach) return false;
        Position = _home;
        return true;
    }
}
