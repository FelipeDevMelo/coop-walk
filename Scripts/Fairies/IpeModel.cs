using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Ipe (Swift) in the cel-shaded style: a golden trumpet tree runner (tools/art/make_ipe.py) posed in
/// code. Her body tells her abilities: long strides and a forward lean when she runs, a ponytail of
/// trumpet flowers that streams behind with speed, a streamlined dive when she dashes, and both hands
/// reaching out to a plant while she grows it, the trumpets of her skirt and hair opening as she pours
/// her magic in. States: idle (a hand on her hip), run, flight, air dash and growing a plant.
/// </summary>
public partial class IpeModel : ToonFairyModel
{
    protected override string ModelPath => "res://Assets/Models/ipe.glb";
    protected override float ModelScale => 1.0f; // the model is about 1.85 tall with her crown

    /// <summary>Horizontal speed above which an airborne Ipe is dashing (a dash is 22, her run 9).</summary>
    private const float DashSpeed = 14f;

    private float _time, _walkTime, _flapTime;
    private float _walk, _air, _dash, _grow;
    private float _trail; // how far the ponytail streams back, eased behind her speed

    /// <summary>What Ipe is doing this frame; everything her pose depends on.</summary>
    public readonly record struct State(bool Airborne, float Speed, bool Dashing, bool Growing);

    public override void Animate(float dt, bool airborne, float speed)
    {
        if (Me == null) return;
        // The dash is seen on every peer from her speed, so it needs no replicated flag
        Pose(dt, new State(airborne, speed, airborne && speed > DashSpeed, Me.MagicActive));
    }

    /// <summary>Poses the skeleton for this frame's state, easing from the previous one.</summary>
    public void Pose(float dt, State s)
    {
        if (Skeleton == null) return;
        _time += dt;
        BeginPose();
        Ease(ref _dash, s.Dashing ? 1 : 0, 12, dt);
        Ease(ref _air, s.Airborne && !s.Dashing ? 1 : 0, 7, dt);
        Ease(ref _walk, s.Airborne ? 0 : Mathf.Clamp(s.Speed / 9f, 0, 1), 6, dt);
        Ease(ref _grow, s.Growing ? 1 : 0, 5, dt);
        Ease(ref _trail, Mathf.Clamp(s.Speed / 9f, 0, 1.4f), 3, dt);
        _walkTime += dt * (4.5f + s.Speed * 1.1f);               // long strides: fewer steps per metre
        _flapTime += dt * Mathf.Lerp(6f, 28f, _air);

        float step = Mathf.Sin(_walkTime);
        float breathe = Mathf.Sin(_time * 2f);
        float pulse = Mathf.Sin(_time * 6f);                        // the rhythm of her growing magic

        // Arms: a hand on her hip at rest; a sprinter's pumping arms; out and back in flight;
        // swept back along her sides in a dash; both reaching to the plant while she grows it
        var rest = new ArmPose(0.0f, 0.1f + 0.03f * breathe, 0.15f);
        var hip = new ArmPose(-0.35f, 0.75f, 0.5f);
        var pumpR = new ArmPose(-0.9f * step, 0.12f, 1.3f);
        var pumpL = new ArmPose(0.9f * step, 0.12f, 1.3f);
        var spread = new ArmPose(0.1f, 1.2f, 0.25f);
        var swept = new ArmPose(-0.75f, 0.25f, 0.05f);
        var reach = new ArmPose(1.35f + 0.04f * pulse, 0.12f, 0.2f);
        var armR = rest.Lerp(pumpR, _walk).Lerp(spread, _air).Lerp(swept, _dash).Lerp(reach, _grow);
        var armL = hip.Lerp(pumpL, _walk).Lerp(spread, _air).Lerp(swept, _dash).Lerp(reach with { Out = 0.2f }, _grow);
        PoseArm("R", 1, armR);
        PoseArm("L", -1, armL);
        float onHip = (1 - _walk) * (1 - _air) * (1 - _dash) * (1 - _grow);
        if (onHip > 0.01)
            Turn("ForeArm_L", new Quaternion(Vector3.Right, armL.Elbow) * new Quaternion(Vector3.Back, 1.4f * onHip));
        // hands open toward the plant while growing it
        Turn("Hand_R", new Quaternion(Vector3.Right, -0.6f * _grow));
        Turn("Hand_L", new Quaternion(Vector3.Right, -0.6f * _grow));

        // Body: leans into the run, flat out in a dash, braced back a little while she channels
        float lean = -0.28f * _walk - 0.12f * _air - 0.9f * _dash + 0.1f * _grow;
        float bounce = Mathf.Abs(step) * 0.06f * _walk + 0.008f * breathe * (1 - _walk);
        float twist = 0.12f * step * _walk;
        Turn("Body", new Quaternion(Vector3.Right, lean) * new Quaternion(Vector3.Up, twist)
                     * new Quaternion(Vector3.Back, 0.05f * (1 - _walk) * (1 - _grow) * (1 - _air)));
        Shift("Body", new Vector3(0, bounce - 0.03f * _grow, 0));
        // the head keeps looking ahead: it counters the lean
        float nod = -0.03f * breathe - 0.6f * lean * 0.6f - 0.08f * _grow;
        Turn("Head", new Quaternion(Vector3.Right, nod) * new Quaternion(Vector3.Up, -twist * 0.8f)
                     * new Quaternion(Vector3.Back, -0.06f * (1 - _walk) * (1 - _grow) * (1 - _air)));

        // Legs: long strides with a high back kick; tucked in flight; trailing straight in a dash;
        // a wide, planted stance while she grows a plant
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "R" : "L";
            float sign = i == 0 ? 1 : -1;
            float phase = i == 0 ? step : -step;
            float kick = Mathf.Max(0, Mathf.Cos(_walkTime + (i == 0 ? 0 : Mathf.Pi)));
            float legFwd = 0.8f * phase * _walk + (i == 0 ? 0.5f : -0.2f) * _air - 0.15f * _dash
                           + (i == 0 ? 0.25f : -0.2f) * _grow;
            float legOut = 0.06f * _air + 0.12f * _grow;
            float shin = -1.3f * kick * _walk - (i == 0 ? 1.2f : 0.4f) * _air - 0.15f * _dash - (i == 0 ? 0.3f : 0.05f) * _grow;
            Turn($"Leg_{side}", new Quaternion(Vector3.Right, legFwd) * new Quaternion(Vector3.Back, sign * legOut));
            Turn($"Shin_{side}", new Quaternion(Vector3.Right, shin));
        }

        // Skirt: bounces with each stride, flares in the air, presses flat in a dash, blooms open with magic
        float open = 0.03f * breathe + 0.25f * _air - 0.2f * _dash + (0.3f + 0.06f * pulse) * _grow;
        float sway = 0.15f * step * _walk;
        Turn("Skirt_F", new Quaternion(Vector3.Right, open - 0.25f * _walk + sway));
        Turn("Skirt_B", new Quaternion(Vector3.Right, -open - 0.15f * _walk - 0.4f * _dash + sway));
        Turn("Skirt_R", new Quaternion(Vector3.Back, open));
        Turn("Skirt_L", new Quaternion(Vector3.Back, -open));

        // Ponytail: hangs and sways at rest, streams back with speed (each link lagging the one before),
        // flies straight out in a dash, lifts and fans as her magic rises through her
        float lift = 0.55f * _trail + 0.9f * _dash + 0.35f * _grow;
        for (int i = 1; i <= 3; i++)
        {
            float wave = Mathf.Sin(_time * 2.4f - i * 0.8f) * 0.06f + Mathf.Sin(_walkTime * 2 - i * 0.9f) * 0.12f * _walk;
            float drop = 0.15f * (1 - Mathf.Min(1, _trail + _dash)) * i;          // droops when she stands
            Turn($"Hair_{i}", new Quaternion(Vector3.Right, lift * (0.35f + 0.15f * i) - drop + wave)
                              * new Quaternion(Vector3.Forward, 0.1f * Mathf.Sin(_time * 1.7f - i) * (1 - _dash)));
        }

        // Wings: long sickles that fold back along her body at rest and in a dash, beat in flight
        float flap = Mathf.Sin(_flapTime) * 0.75f * _air + 0.08f * Mathf.Sin(_time * 3f) * (1 - _air);
        float fold = -0.35f * (1 - _air) - 0.8f * _dash + 0.15f * _grow;
        Turn("Wing_R", new Quaternion(Vector3.Up, fold - flap) * new Quaternion(Vector3.Right, 1.1f * _dash));
        Turn("Wing_L", new Quaternion(Vector3.Up, -fold + flap) * new Quaternion(Vector3.Right, 1.1f * _dash));

        Apply();
    }
}
