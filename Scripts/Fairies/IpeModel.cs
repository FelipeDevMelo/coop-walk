using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Ipe (Swift) in the cel-shaded style: a little ipe-amarelo in bloom (tools/art/make_ipe.py), a chubby
/// trunk on root feet under a big crown of golden trumpets, posed in code. Her body tells her abilities:
/// her root feet scurry fast, the side tufts of her crown stream back with speed and fly straight out in
/// a dash, and while she grows a plant she raises her branch arms and her crown sways with the magic.
/// States: idle, run, flight, air dash and growing a plant.
/// </summary>
public partial class IpeModel : ToonFairyModel
{
    protected override string ModelPath => "res://Assets/Models/ipe.glb";
    protected override float ModelScale => 1.2f; // the model is about 1.5 tall; fairies are about 1.8

    /// <summary>Horizontal speed above which an airborne Ipe is dashing (a dash is 22, her run 9).</summary>
    private const float DashSpeed = 14f;

    private float _time, _walkTime, _flapTime;
    private float _walk, _air, _dash, _grow;
    private float _trail; // how far the tufts stream back, eased behind her speed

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
        _walkTime += dt * (6f + s.Speed * 1.6f);                  // short legs: quick, scurrying steps
        _flapTime += dt * Mathf.Lerp(6f, 30f, Mathf.Max(_air, _dash * 0.4f));

        float step = Mathf.Sin(_walkTime);
        float breathe = Mathf.Sin(_time * 2f);
        float pulse = Mathf.Sin(_time * 6f);                        // the rhythm of her growing magic

        // Arms: little branches swinging as she runs, out for balance in the air, swept back in a
        // dash, raised up and forward to the plant while she grows it
        var rest = new ArmPose(0.05f, 0.25f + 0.04f * breathe, 0.2f);
        var armR = rest with { Forward = rest.Forward - 0.9f * step * _walk, Elbow = rest.Elbow + 0.5f * _walk };
        var armL = rest with { Forward = rest.Forward + 0.9f * step * _walk, Elbow = rest.Elbow + 0.5f * _walk };
        var spread = new ArmPose(0.2f, 1.25f, 0.3f);
        var swept = new ArmPose(-1.0f, 0.35f, 0.1f);
        var reach = new ArmPose(2.2f + 0.06f * pulse, 0.35f, 0.25f);
        armR = armR.Lerp(spread, _air).Lerp(swept, _dash).Lerp(reach, _grow);
        armL = armL.Lerp(spread, _air).Lerp(swept, _dash).Lerp(reach, _grow);
        PoseArm("R", 1, armR);
        PoseArm("L", -1, armL);

        // Body: a bouncy waddle when she runs, flat out in a dash, swaying with the magic
        float lean = -0.2f * _walk - 0.1f * _air - 1.0f * _dash + 0.08f * _grow;
        float waddle = 0.1f * step * _walk + 0.08f * Mathf.Sin(_time * 3f) * _grow;
        Turn("Body", new Quaternion(Vector3.Right, lean) * new Quaternion(Vector3.Back, waddle));
        Shift("Body", new Vector3(0, Mathf.Abs(step) * 0.07f * _walk + 0.01f * breathe * (1 - _walk), 0));
        // the crown keeps looking ahead, a little bob behind each step
        float nod = 0.03f * breathe - 0.5f * lean + 0.06f * Mathf.Abs(step) * _walk - 0.15f * _grow;
        Turn("Head", new Quaternion(Vector3.Right, nod) * new Quaternion(Vector3.Back, -waddle * 0.7f));

        // Root feet: quick little steps; dangle in the air; trail behind in a dash
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "R" : "L";
            float phase = i == 0 ? step : -step;
            float lift = Mathf.Max(0, Mathf.Cos(_walkTime + (i == 0 ? 0 : Mathf.Pi))) * 0.12f * _walk;
            Shift($"Foot_{side}", new Vector3(0, lift + 0.08f * _air + 0.1f * _dash, -0.2f * phase * _walk + 0.15f * _dash));
            Turn($"Foot_{side}", new Quaternion(Vector3.Right, -0.4f * phase * _walk + 0.5f * _air - 0.6f * _dash));
        }

        // Side tufts: bounce on each step, stream back with speed, fly straight out in a dash, perk up
        // and sway while she channels
        float back = 0.5f * _trail + 0.6f * _dash;
        float bob = 0.12f * step * _walk + 0.05f * Mathf.Sin(_time * 2.3f) + 0.15f * pulse * _grow;
        float perk = 0.35f * _grow - 0.15f * _dash;
        Turn("Tuft_R", new Quaternion(Vector3.Up, back) * new Quaternion(Vector3.Back, perk + bob));
        Turn("Tuft_L", new Quaternion(Vector3.Up, -back) * new Quaternion(Vector3.Back, -perk - bob));

        // Seed wings: a lazy flutter on the ground, a fast beat in flight, folded back in a dash
        float flap = Mathf.Sin(_flapTime) * Mathf.Lerp(0.12f, 0.75f, _air);
        float fold = 0.2f * (1 - _air) - 0.7f * _dash;
        Turn("Wing_R", new Quaternion(Vector3.Up, fold - flap));
        Turn("Wing_L", new Quaternion(Vector3.Up, -fold + flap));

        Apply();
    }
}
