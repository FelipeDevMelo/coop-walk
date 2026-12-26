using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Irupe (Lantern) in the cel-shaded style: the Victoria water lily by moonlight (tools/art/make_irupe.py),
/// tall and serene, posed in code. She never quite touches the ground: she floats and glides, her long
/// petal gown trailing behind. She carries her light as an orb of moonlight between her hands; when she
/// shines, she lifts it above her head, the orb, her crescent and her lily pad halo brighten, and her gown
/// opens like the lily blooming at night. States: idle, gliding, flight and shining.
/// </summary>
public partial class IrupeModel : ToonFairyModel
{
    protected override string ModelPath => "res://Assets/Models/irupe.glb";
    protected override float ModelScale => 0.95f; // the model is about 1.9 tall with her halo

    private float _time, _glideTime, _flapTime;
    private float _walk, _air, _shine;

    /// <summary>What Irupe is doing this frame; everything her pose depends on.</summary>
    public readonly record struct State(bool Airborne, float Speed, bool Shining);

    public override void Animate(float dt, bool airborne, float speed)
    {
        if (Me == null) return;
        Pose(dt, new State(airborne, speed, Me.MagicActive));
    }

    public override void Idle(float dt) => Pose(dt, default);

    /// <summary>Poses the skeleton for this frame's state, easing from the previous one.</summary>
    public void Pose(float dt, State s)
    {
        if (Skeleton == null) return;
        _time += dt;
        BeginPose();
        Ease(ref _air, s.Airborne ? 1 : 0, 4, dt);                   // everything about her is unhurried
        Ease(ref _walk, s.Airborne ? 0 : Mathf.Clamp(s.Speed / 6f, 0, 1), 4, dt);
        Ease(ref _shine, s.Shining ? 1 : 0, 3, dt);
        _glideTime += dt * (2f + s.Speed * 0.5f);
        _flapTime += dt * Mathf.Lerp(3f, 9f, _air);                 // a moth's slow, deep beat

        float drift = Mathf.Sin(_time * 1.6f);
        float glide = Mathf.Sin(_glideTime);

        // Floating: a slow hover a little off the ground, a deeper sway in flight
        Shift("Body", new Vector3(0, 0.05f + 0.035f * drift + 0.05f * _shine, 0));
        float lean = -0.12f * _walk - 0.05f * _air - 0.06f * _shine;
        Turn("Body", new Quaternion(Vector3.Right, lean) * new Quaternion(Vector3.Back, 0.04f * glide * _walk + 0.03f * drift * _air));
        float tilt = 0.03f * Mathf.Sin(_time * 0.9f);
        Turn("Head", new Quaternion(Vector3.Right, -lean * 0.5f + 0.04f - 0.22f * _shine) * new Quaternion(Vector3.Back, tilt));

        // Arms: cupping the orb at rest and while gliding, opening gracefully in flight, raised overhead,
        // holding the orb up, while she shines
        var cup = new ArmPose(0.05f + 0.03f * drift, 0.0f, 0.1f);
        var open = new ArmPose(0.35f, 1.05f, 0.35f);
        var raise = new ArmPose(2.55f, 0.25f, 0.35f);
        var arm = cup.Lerp(open, _air).Lerp(raise, _shine);
        PoseArm("R", 1, arm);
        PoseArm("L", -1, arm);

        // The orb: held between her hands, floating a little in front in flight, rising over her head when she shines
        var orb = new Vector3(0, 0.02f * Mathf.Sin(_time * 2.3f), 0)
                  + new Vector3(0, 0.08f, -0.12f) * _air
                  + new Vector3(0, 0.78f, 0.22f) * _shine;
        Shift("Orb", orb);
        SetGlow("MoonGlow", 0.9f + 1.6f * _shine + 0.15f * Mathf.Sin(_time * 3f));
        SetGlow("MoonIris", 0.35f + 0.6f * _shine);

        // Halo: always turned to the viewer like the moon in the sky (never seen edge on), slowly spinning,
        // faster as her light rises
        Turn("Halo", new Quaternion(Vector3.Up, HaloYaw()) * new Quaternion(Vector3.Forward, _time * (0.25f + 0.8f * _shine)));
        // Hair floats behind her, lifted by her light
        Turn("Hair", new Quaternion(Vector3.Right, 0.06f * drift - 0.25f * _walk - 0.15f * _air - 0.2f * _shine));

        // Gown: trails back as she glides, sways in flight, opens like a blooming lily when she shines
        float bloom = 0.55f * _shine + 0.04f * drift;
        float trail = 0.3f * _walk + 0.12f * _air;
        float sway = 0.06f * glide * _walk + 0.05f * Mathf.Sin(_time * 1.1f) * _air;
        Turn("Skirt_F", new Quaternion(Vector3.Right, bloom - trail + sway));
        Turn("Skirt_B", new Quaternion(Vector3.Right, -bloom - trail * 0.8f + sway));
        Turn("Skirt_R", new Quaternion(Vector3.Back, bloom + 0.1f * _air));
        Turn("Skirt_L", new Quaternion(Vector3.Back, -bloom - 0.1f * _air));

        // Luna moth wings: a slow open and close at rest, deep beats in flight, spread wide in her light
        float flap = Mathf.Sin(_flapTime) * Mathf.Lerp(0.12f, 0.6f, _air);
        float spread = 0.15f + 0.35f * _shine;
        Turn("Wing_R", new Quaternion(Vector3.Up, spread - flap));
        Turn("Wing_L", new Quaternion(Vector3.Up, -spread + flap));

        Apply();
    }

    /// <summary>The turn around her up axis that faces the halo to the camera drawing this view.</summary>
    private float HaloYaw()
    {
        var cam = GetViewport()?.GetCamera3D();
        if (cam == null) return 0;
        var toCam = Skeleton.GlobalBasis.Inverse() * (cam.GlobalPosition - Skeleton.GlobalPosition);
        return Mathf.Clamp(Mathf.Atan2(-toCam.X, -toCam.Z), -1.4f, 1.4f);   // never quite turned edge on behind her
    }
}
