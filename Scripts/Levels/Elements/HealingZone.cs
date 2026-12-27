using Godot;
using System;
using System.Collections.Generic;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// A stretch of the area that comes back to life when its puzzle is solved, before the whole area blooms:
/// a wave of light spreads from the center, everything it passes takes its restored color, and flowers
/// sprout behind it. The toon shader does the coloring from one global value per zone, so materials stay
/// shared. Every peer works it out from the trigger's replicated state, late joiners included.
/// </summary>
public partial class HealingZone : Node3D
{
    /// <summary>How many zones the shader knows (heal_zone_0.. in project.godot).</summary>
    public const int Slots = 5;
    private const double SpreadSeconds = 4.5;

    [Export] public int Slot { get; set; }
    [Export] public float Radius { get; set; } = 40f;
    [Export] public NodePath Trigger { get; set; } = "";

    /// <summary>Models under this node that grow when the wave reaches them.</summary>
    public List<Node3D> Sprouts { get; } = new();

    public bool Healed { get; private set; }

    /// <summary>Whether a place is in this zone, and it has healed.</summary>
    public bool Covers(Vector3 position, float margin = 0) =>
        Healed && new Vector2(position.X - GlobalPosition.X, position.Z - GlobalPosition.Z).Length() < Radius + margin;

    /// <summary>The zone has just started to heal.</summary>
    public event Action HealedNow;

    private ITrigger _trigger;
    private Tween _tween;

    public override void _Ready()
    {
        _trigger = GetNodeOrNull(Trigger) as ITrigger;
        if (_trigger == null) GD.PushWarning($"{Name}: trigger '{Trigger}' not found or not a trigger");
        foreach (var sprout in Sprouts) sprout.Visible = false;
        Spread(0, 0);
    }

    public override void _ExitTree()
    {
        _tween?.Kill(); // quitting halfway: it holds on to the sprouts' models
        Spread(0, 0);
    }

    public override void _Process(double delta)
    {
        if (_trigger is not { IsActive: true }) return;
        SetProcess(false); // once healed it stays so
        Heal();
    }

    private void Heal()
    {
        Healed = true;
        GD.Print($"{Name} heals");
        HealedNow?.Invoke();
        var tween = _tween = CreateTween().SetParallel();
        // The edge of the wave glows while it travels and fades as it arrives
        tween.TweenMethod(Callable.From<float>(t => Spread(Radius * t, 1f - t)), 0f, 1f, SpreadSeconds)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        foreach (var sprout in Sprouts)
        {
            float away = new Vector2(sprout.Position.X, sprout.Position.Z).Length() / Radius;
            var full = sprout.Scale;
            tween.TweenCallback(Callable.From(() =>
            {
                sprout.Scale = full * 0.01f;
                sprout.Visible = true;
            })).SetDelay(away * SpreadSeconds);
            tween.TweenProperty(sprout, "scale", full, 1.2).From(full * 0.01f).SetDelay(away * SpreadSeconds)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
    }

    private void Spread(float radius, float glow)
    {
        var at = IsInsideTree() ? GlobalPosition : Vector3.Zero;
        RenderingServer.GlobalShaderParameterSet($"heal_zone_{Slot}", new Vector4(at.X, at.Z, radius, glow));
    }

    /// <summary>Gives a toon material the color it takes inside healed zones.</summary>
    public static void Paint(ShaderMaterial material, Color restored)
    {
        var c = restored.SrgbToLinear();
        material.SetShaderParameter("restored", new Vector3(c.R, c.G, c.B));
        material.SetShaderParameter("heals", 1f);
    }
}
