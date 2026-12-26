using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Sumare (Small) in the cel-shaded style: a moth orchid (tools/art/make_sumare.py) posed in code.
/// Her body tells her abilities: the broad petals are her ears and perk up when she talks to an
/// animal, the antennae twitch, the petal skirt flares in flight and closes into a bud when Jaru
/// throws her. States: idle, walk, flight, riding (and the frog's tongue pull), held on Jaru's head,
/// and thrown.
/// </summary>
public partial class SumareModel : ToonFairyModel
{
    protected override string ModelPath => "res://Assets/Models/sumare.glb";
    protected override float ModelScale => 1.4f; // the model is about 1.25 tall; fairies are about 1.8

    private float _time, _walkTime, _flapTime;
    private float _walk, _air, _held, _bud, _ride, _reel, _listen;

    /// <summary>What Sumare is doing this frame; everything her pose depends on.</summary>
    public readonly record struct State(bool Airborne, float Speed, bool Held, bool Launched, bool Riding,
        bool Reeling, bool Listening);

    public override void Animate(float dt, bool airborne, float speed)
    {
        if (Me == null) return;
        bool riding = Me.Riding >= 0;
        Pose(dt, new State(airborne && !riding, speed, Me.HeldBy != null, Me.Launched, riding, Me.Reeling,
            Me.MagicActive || riding));
    }

    public override void Idle(float dt) => Pose(dt, default);

    /// <summary>Poses the skeleton for this frame's state, easing from the previous one.</summary>
    public void Pose(float dt, State s)
    {
        if (Skeleton == null) return;
        _time += dt;
        BeginPose();
        bool still = s.Held || s.Launched || s.Riding;
        Ease(ref _air, s.Airborne && !still ? 1 : 0, 7, dt);
        Ease(ref _walk, s.Airborne || still ? 0 : Mathf.Clamp(s.Speed / 6f, 0, 1), 6, dt);
        Ease(ref _held, s.Held ? 1 : 0, 6, dt);
        Ease(ref _bud, s.Launched ? 1 : 0, 9, dt);
        Ease(ref _ride, s.Riding ? 1 : 0, 6, dt);
        Ease(ref _reel, s.Reeling ? 1 : 0, 6, dt);
        Ease(ref _listen, s.Listening ? 1 : 0, 4, dt);
        _walkTime += dt * (5f + s.Speed * 1.8f);                 // quick, light steps
        _flapTime += dt * Mathf.Lerp(5f, 30f, Mathf.Max(_air, _bud * 0.3f));

        float step = Mathf.Sin(_walkTime);
        float breathe = Mathf.Sin(_time * 2.2f);

        // Arms: small swings while walking, out for balance in the air, reins when riding,
        // a tug on the frog's tongue, a hold on Jaru's head, hugging herself into a bud when thrown
        var arm = new ArmPose(0.05f, 0.1f + 0.03f * breathe, 0.15f);
        var armR = arm with { Forward = arm.Forward - 0.5f * step * _walk };
        var armL = arm with { Forward = arm.Forward + 0.5f * step * _walk };
        var spread = new ArmPose(0.2f, 1.1f, 0.3f);
        var reins = new ArmPose(1.0f, 0.1f, 0.7f);
        var tug = new ArmPose(1.35f, 0.05f, 1.1f);
        var grip = new ArmPose(0.6f, 0.35f, 0.4f);
        var hug = new ArmPose(0.9f, -0.55f, 1.7f);
        armR = armR.Lerp(spread, _air).Lerp(reins, _ride).Lerp(tug, _reel).Lerp(grip, _held).Lerp(hug, _bud);
        armL = armL.Lerp(spread, _air).Lerp(reins, _ride).Lerp(tug, _reel).Lerp(grip, _held).Lerp(hug, _bud);
        PoseArm("R", 1, armR);
        PoseArm("L", -1, armL);

        // Body: a bouncy skip, leaning forward eagerly; back on a tug; curled forward as a bud
        float lean = -0.1f * _walk - 0.12f * _air - 0.12f * _ride + 0.22f * _reel - 0.35f * _bud;
        float bounce = Mathf.Abs(step) * 0.05f * _walk + 0.01f * breathe * (1 - _walk);
        Turn("Body", new Quaternion(Vector3.Right, lean) * new Quaternion(Vector3.Back, 0.06f * step * _walk));
        Shift("Body", new Vector3(0, bounce, 0));
        float nod = -0.03f * breathe - 0.25f * _bud + 0.05f * _listen;
        Turn("Head", new Quaternion(Vector3.Right, nod) * new Quaternion(Vector3.Back, -0.05f * step * _walk));

        // Legs: stalks that step; trail in the air; sit astride the frog; sit on Jaru's head; tuck as a bud
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "R" : "L";
            float sign = i == 0 ? 1 : -1;
            float phase = i == 0 ? step : -step;
            float lift = Mathf.Max(0, Mathf.Cos(_walkTime + (i == 0 ? 0 : Mathf.Pi)));
            float legFwd = 0.55f * phase * _walk - 0.35f * _air + 1.1f * _ride + 1.3f * _held + 1.6f * _bud;
            float legOut = 0.12f * _air + 0.45f * _ride + 0.15f * _held;
            float shin = -0.7f * lift * _walk - 0.6f * _air - 0.9f * _ride - 1.2f * _held - 2.1f * _bud;
            Turn($"Leg_{side}", new Quaternion(Vector3.Right, legFwd) * new Quaternion(Vector3.Back, sign * legOut));
            Turn($"Shin_{side}", new Quaternion(Vector3.Right, shin));
        }

        // Skirt: sways as she walks, flares open in the air and when sitting, closes into a bud when thrown
        float open = 0.04f * breathe + 0.3f * _air + 0.25f * _ride + 0.2f * _held - 0.75f * _bud;
        float sway = 0.12f * step * _walk;
        Turn("Skirt_F", new Quaternion(Vector3.Right, open + 0.25f * _ride + sway));
        Turn("Skirt_B", new Quaternion(Vector3.Right, -open + sway));
        Turn("Skirt_R", new Quaternion(Vector3.Back, open + 0.1f * _ride));
        Turn("Skirt_L", new Quaternion(Vector3.Back, -open - 0.1f * _ride));

        // Ear petals: perk up and turn forward when she listens to an animal, flutter as she runs,
        // fold down tight as a bud
        float ear = 0.6f * _listen + 0.05f * Mathf.Sin(_time * 3.1f) + 0.1f * step * _walk - 0.6f * _bud;
        float earForward = 0.45f * _listen - 0.3f * _bud;
        Turn("Petal_R", new Quaternion(Vector3.Back, ear) * new Quaternion(Vector3.Up, earForward));
        Turn("Petal_L", new Quaternion(Vector3.Back, -ear) * new Quaternion(Vector3.Up, -earForward));

        // Antennae: always a little alive; up and twitching when she listens
        float twitch = 0.08f * Mathf.Sin(_time * 4.3f) + 0.15f * _listen * Mathf.Sin(_time * 11f);
        Turn("Antenna_R", new Quaternion(Vector3.Back, twitch + 0.2f * _listen));
        Turn("Antenna_L", new Quaternion(Vector3.Back, -twitch - 0.2f * _listen));

        // Wings: a slow flutter on the ground, a fast beat in her short flights, folded as a bud
        float flap = Mathf.Sin(_flapTime) * Mathf.Lerp(0.15f, 0.8f, _air) * (1 - _bud);
        Turn("Wing_R", new Quaternion(Vector3.Up, 0.2f - flap + 0.5f * _bud));
        Turn("Wing_L", new Quaternion(Vector3.Up, -0.2f + flap - 0.5f * _bud));

        Apply();
    }
}
