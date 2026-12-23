using Godot;

namespace CoopWalk.Bots;

/// <summary>
/// Heavy clings to a spiny wall and creeps up a little, so a flyer can land on her head and
/// recharge on the way up. She stays until the mind lets go.
/// </summary>
public sealed class ClingTask : BotTask
{
    // Low enough that a flyer reaches her head (2.3 m above her feet) from the ground: a flight rises 4.2 m
    private const float ClimbHeight = 1.6f;

    private float _startY;

    public ClingTask(Affordance target) : base(target) { }

    public override string Describe => "clings to the spiny wall";

    protected override TaskStatus Run(float dt)
    {
        Me.FollowTarget = null;
        var wall = (ClingSurface)Target.Element;
        if (Me.Clinging)
        {
            Me.Intent.Goal = null;
            Me.Intent.Cling = false;
            float top = wall.GlobalPosition.Y + wall.Size.Y - Me.BodyHeight - 0.3f;
            bool climb = Me.GlobalPosition.Y < Mathf.Min(_startY + ClimbHeight, top);
            Me.Intent.Creep = climb ? new Vector2(0, -1) : Vector2.Zero;
            return TaskStatus.Holding;
        }
        if (Me.Carrying != null) Director.Game.Carry.BotGrab(Me, null);

        // The face of the wall on her side, at the nearest point along it
        var basis = wall.GlobalBasis;
        var normal = basis.Z.Normalized();
        var offset = Me.GlobalPosition - wall.GlobalPosition;
        if (offset.Dot(normal) < 0) normal = -normal;
        float along = Mathf.Clamp(offset.Dot(basis.X.Normalized()), -wall.Size.X / 2 + 0.6f, wall.Size.X / 2 - 0.6f);
        var spot = wall.GlobalPosition + basis.X.Normalized() * along + normal * (wall.Size.Z / 2 + Me.Radius + 0.02f);
        spot.Y = Me.GlobalPosition.Y;

        if (Reach(spot, 0.2f)) // the spines hold within 0.45 m of her body
        {
            Me.Intent.LookAt = spot - normal * 2f;
            Me.Intent.Goal = null;
            // Turned toward the wall: take hold
            if (Me.Forward.Dot(-normal) > 0.95f)
            {
                Me.FaceDirection(-normal);
                _startY = Me.GlobalPosition.Y;
                Me.Intent.Cling = true;
                Me.Intent.Hold = true;
            }
        }
        return Stuck ? Fail("cannot get to the wall") : TaskStatus.Working;
    }

    public override void Stop()
    {
        Me.Intent.Cling = Me.Intent.Hold = false;
        Me.Intent.Creep = Vector2.Zero;
        Me.Clinging = false;
    }
}
