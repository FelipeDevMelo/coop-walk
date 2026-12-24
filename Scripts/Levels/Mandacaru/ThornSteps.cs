using Godot;
using System.Collections.Generic;

namespace CoopWalk.Levels.Mandacaru;

/// <summary>
/// A withered stretch of the climb: a door made of the steps themselves. Closed, the thorns are drawn back
/// into the trunk, only a few tips showing; open, they grow out one after the other, vines and all.
/// Add it to the level at the colossus' foot with <see cref="Create"/>.
/// </summary>
public partial class ThornSteps : Door
{
    private const float Withdrawn = 5.8f;
    private const double GrowSeconds = 1.2, StaggerSeconds = 0.18;

    private int _first, _last;
    private Vector3[] _walkable;
    private Node3D _axis; // back at the colossus' foot
    private Node3D _vines;
    private readonly List<AnimatableBody3D> _steps = new();
    private Tween _growth;

    /// <param name="foot">The colossus' foot.</param>
    /// <param name="first">The first missing step.</param>
    /// <param name="last">The last missing step.</param>
    /// <param name="walkable">Everything bots walk on around here, from the foot; the door cuts the missing middle out while closed.</param>
    public static ThornSteps Create(string name, Vector3 foot, int first, int last, Vector3[] walkable)
    {
        float middle = (first + last) / 2f;
        return new ThornSteps
        {
            Name = name, StaysOpen = true, _first = first, _last = last, _walkable = walkable,
            Size = new Vector3(6.5f, 6, 7),
            Transform = new Transform3D(Climb.StepBasis(middle), foot + Climb.Along(middle, 0, 3)),
        };
    }

    private Transform3D ToDoor(Vector3 foot) => Transform.AffineInverse() * new Transform3D(Basis.Identity, foot);
    private Vector3 Foot => Position - Climb.Along((_first + _last) / 2f, 0, 3);

    public override Vector3[] WalkableWhenOpen => System.Array.ConvertAll(_walkable, p => ToDoor(Foot) * p);

    protected override void Build()
    {
        _axis = new Node3D { Transform = ToDoor(Foot) };
        AddChild(_axis);
        var material = Climb.Material();
        for (int i = _first; i <= _last; i++)
        {
            var step = new AnimatableBody3D { Name = $"Step{i}", SyncToPhysics = false, Transform = new Transform3D(Climb.StepBasis(i), At(i, grown: false)) };
            step.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Climb.StepSize }, Position = Vector3.Down * Climb.StepSize.Y / 2 });
            Climb.Thorn(step, i, material);
            _axis.AddChild(step);
            _steps.Add(step);
        }
        // Drawn in around the trunk's axis, the vines are inside it
        _vines = new Node3D { Scale = Shrunk, Visible = false };
        Climb.Vines(_vines, _first, _last, material);
        _axis.AddChild(_vines);
    }

    private static readonly Vector3 Shrunk = new(0.55f, 1, 0.55f);

    private static Vector3 At(int i, bool grown) => Climb.StepTop(i) - (grown ? Vector3.Zero : Climb.StepBasis(i).X * Withdrawn);

    protected override void Animate()
    {
        _growth?.Kill();
        _growth = CreateTween().SetParallel().SetProcessMode(Tween.TweenProcessMode.Physics);
        _vines.Visible = true;
        _growth.TweenProperty(_vines, "scale", Open ? Vector3.One : Shrunk, GrowSeconds + _steps.Count * StaggerSeconds).SetTrans(Tween.TransitionType.Sine);
        for (int n = 0; n < _steps.Count; n++)
            _growth.TweenProperty(_steps[n], "position", At(_first + n, Open), GrowSeconds)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out).SetDelay(n * StaggerSeconds);
    }

    public override void _ExitTree() => _growth?.Kill();
}
