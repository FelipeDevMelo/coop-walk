using Godot;
using System.Linq;

namespace CoopWalk.Levels.Elements;

/// <summary>
/// An animal the Small fairy can talk to and ride, waiting at a fixed spot (only the frog so far).
/// Which mount she rides is replicated on the fairy herself, so every peer just moves the model
/// under her; once she gets off it waits right there, on the ground beside her (host decides,
/// <see cref="Rest"/> is replicated). Left up on a ledge, it hops down when she stands below. Only a saddled animal can be ridden; the others
/// just hop about. One may be asleep until the Lantern fairy's light wakes it (host decides,
/// <see cref="Asleep"/> is replicated). While ridden, the frog's tongue can catch a
/// <see cref="TongueTarget"/>. Origin at floor level.
/// </summary>
public partial class AnimalMount : Node3D, IHostSimulated
{
    public const string Group = "mounts";

    [Export] public bool Saddled { get; set; } = true;

    [Export]
    public bool Asleep
    {
        get => _asleep;
        set
        {
            if (_asleep == value) return;
            _asleep = value;
            if (value || _body == null) return;
            GD.Print($"{Name} wakes up");
            // Awake, it hops out of its hiding place to where it can be ridden
            _home += -Transform.Basis.Z * 3f;
            Rest = _home;
        }
    }

    public bool Simulate { get; set; }

    /// <summary>Where it waits while nobody rides it, in its parent's space.</summary>
    [Export]
    public Vector3 Rest
    {
        get => _rest;
        set
        {
            _rest = value;
            _awaiting = 0;
        }
    }

    public bool CanRide => Saddled && !_asleep;

    /// <summary>Asleep, but a light is bothering it: it squints, grumbles and turns away. Every peer.</summary>
    public bool Stirring { get; private set; }

    private bool _asleep;
    private const float BesideHer = 1.1f, StepHeight = 0.6f;
    private const float CallReach = 5f, CallDepth = 1.5f, CallSeconds = 0.8f; // she stands below it this long
    private const float CheckSeconds = 0.5f;

    private Vector3 _home, _rest;
    private Vector3 _firm;    // the last ground it stood on, in world space
    private bool _ridden;
    private float _awaiting;  // a client: time left to hear from the host where it stays
    private float _below, _check;
    private Node3D _body;
    private Node3D _eyes;
    private Label3D _snore;
    private MeshInstance3D _tongue;
    private float _hopOffset;
    private bool _lit;
    private float _stir;   // time into the current grumble
    private float _turn;   // how far it has turned away from the light
    private float _extend; // how far the tongue is out, 0..1

    public override void _Ready()
    {
        AddToGroup(Group);
        _home = _rest = Position;
        _firm = GlobalPosition;
        _hopOffset = Mathf.PosMod(Name.ToString().Hash() * 0.37f, 4f);
        _body = new Node3D();
        AddChild(_body);
        _eyes = new Node3D();
        _body.AddChild(_eyes);

        var green = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.75f, 0.25f) };
        var dark = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.08f, 0.05f) };
        Ball(_body, green, 0.45f, new Vector3(0, 0.3f, 0), new Vector3(1.1f, 0.65f, 1.3f));
        foreach (float side in new[] { -1f, 1f })
        {
            Ball(_body, green, 0.14f, new Vector3(side * 0.22f, 0.62f, -0.4f), Vector3.One);
            Ball(_eyes, dark, 0.07f, new Vector3(side * 0.22f, 0.66f, -0.52f), Vector3.One);
            Ball(_body, green, 0.2f, new Vector3(side * 0.45f, 0.15f, 0.3f), new Vector3(0.8f, 0.7f, 1.6f));
        }
        if (Saddled) BuildSaddle();

        _snore = WorldLabels.Tag(26);
        _snore.Text = "z Z z";
        _snore.Modulate = new Color("CFE3F2");
        AddChild(_snore);

        _tongue = new MeshInstance3D
        {
            TopLevel = true,
            Visible = false,
            Mesh = new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.1f, Height = 1f, RadialSegments = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("E07A8A"), Roughness = 0.4f },
        };
        AddChild(_tongue);
        AddChild(Net.LevelSync(SceneReplicationConfig.ReplicationMode.OnChange, ":Asleep", ":Rest"));
    }

    /// <summary>Called every frame on every peer with the fairy riding this animal, or null.</summary>
    public void Follow(FairyCharacter rider)
    {
        float dt = (float)GetProcessDeltaTime();
        if (rider != null)
        {
            GlobalPosition = rider.GlobalPosition;
            Rotation = new Vector3(0, rider.Rotation.Y, 0);
            _ridden = true;
            return;
        }
        if (_ridden)
        {
            _ridden = false;
            if (Simulate) StayHere();
            else _awaiting = 1f;
        }
        if (_awaiting > 0) _awaiting -= dt;
        else Position = Position.MoveToward(Rest, Mathf.Max(4f, Position.DistanceTo(Rest) * 5f) * dt);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Simulate || !Saddled || _asleep) return;
        if (_ridden)
        {
            if (GroundUnder(GlobalPosition, 0.5f) is { } under) _firm = under;
            return;
        }
        float dt = (float)delta;
        var small = GetTree().GetNodesInGroup(FairyCharacter.Group).OfType<FairyCharacter>().First(f => f.Fairy == FairyType.Small);
        var away = small.GlobalPosition - GlobalPosition;
        bool below = away.Y < -CallDepth && new Vector2(away.X, away.Z).Length() < CallReach && GroundUnder(small.GlobalPosition, 0.5f) != null;
        _below = below ? _below + dt : 0;
        if (_below > CallSeconds)
        {
            GD.Print($"{Name} hops down to her");
            GlobalPosition = GroundUnder(small.GlobalPosition, 0.5f).Value;
            StayHere();
        }
        // What it stood on may go away (a withered flower, a bridge let go)
        if ((_check += dt) < CheckSeconds) return;
        _check = 0;
        var here = ToWorld(Rest);
        if (GroundUnder(here, 0.3f) == null) Stay(GroundUnder(here, 200f) ?? Fallback());
    }

    /// <summary>Host: she got off (or fell). It steps aside onto level ground next to her, wherever that is.</summary>
    private void StayHere()
    {
        if (GroundUnder(GlobalPosition, 200f) is not { } ground)
        {
            Stay(Fallback());
            return;
        }
        foreach (float turn in new[] { 0f, 0.5f, -0.5f, 0.25f, -0.25f, 1f })
        {
            var aside = GlobalBasis.Z.Rotated(Vector3.Up, turn * Mathf.Pi) * BesideHer; // behind her first
            var from = ground + Vector3.Up * StepHeight;
            if (Hit(from, from + aside * 1.4f) != null) continue;
            if (GroundUnder(ground + aside, StepHeight) is not { } spot) continue;
            Stay(spot);
            return;
        }
        Stay(ground);
    }

    private void Stay(Vector3 spot)
    {
        _firm = spot;
        Rest = GetParent<Node3D>().ToLocal(spot);
    }

    /// <summary>The last ground it stood on, if it is still there, or where it lives.</summary>
    private Vector3 Fallback() => GroundUnder(_firm, 0.5f) ?? ToWorld(_home);

    private Vector3 ToWorld(Vector3 local) => GetParent<Node3D>().ToGlobal(local);

    /// <summary>Ground at most this far below a point (or a step above it), and not down in a pit.</summary>
    private Vector3? GroundUnder(Vector3 point, float depth) =>
        Hit(point + Vector3.Up * StepHeight, point + Vector3.Down * depth) is { } hit && hit.Y > Level.ActiveFallLimit + 1f ? hit : null;

    private Vector3? Hit(Vector3 from, Vector3 to)
    {
        using var query = PhysicsRayQueryParameters3D.Create(from, to);
        var fairies = new Godot.Collections.Array<Rid>();
        foreach (var fairy in GetTree().GetNodesInGroup(FairyCharacter.Group).OfType<FairyCharacter>()) fairies.Add(fairy.GetRid());
        query.Exclude = fairies;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count > 0 ? hit["position"].AsVector3() : null;
    }

    /// <summary>Every frame on every peer: whether a soft light (Irupe's, magic off) reaches it.</summary>
    public void Bother(bool lit) => _lit = lit;

    /// <summary>
    /// Every frame on every peer: the tongue stretched toward a world point (<paramref name="reach"/>
    /// 0..1 of the way, for shooting and pulling back), or hidden. Unset reach animates it out.
    /// </summary>
    public void ShowTongue(Vector3? target, float? reach = null)
    {
        _extend = target.HasValue ? reach ?? Mathf.MoveToward(_extend, 1f, (float)GetProcessDeltaTime() * 7f) : 0f;
        _tongue.Visible = target.HasValue && _extend > 0.02f;
        if (!_tongue.Visible) return;
        var mouth = _body.GlobalTransform * new Vector3(0, 0.45f, -0.6f);
        var along = (target.Value - mouth) * _extend;
        var up = along.Normalized();
        var side = up.Cross(Mathf.Abs(up.Y) > 0.99f ? Vector3.Right : Vector3.Up).Normalized();
        _tongue.GlobalTransform = new Transform3D(new Basis(side, up, side.Cross(up)) * Basis.FromScale(new Vector3(1, along.Length(), 1)), mouth + along / 2);
    }

    public override void _Process(double delta)
    {
        float t = Time.GetTicksMsec() / 1000f, dt = (float)delta;
        // A light on its face makes it grumble now and then and turn its back: light matters to it
        _stir = _asleep && _lit ? _stir + dt : 0f;
        Stirring = _stir > 0.3f && Mathf.PosMod(_stir, 2.6f) < 0.7f;
        _turn = Mathf.MoveToward(_turn, _asleep && _lit ? 0.9f : 0f, 1.5f * dt);
        _body.Rotation = new Vector3(0, _turn, 0);
        _eyes.Visible = !_asleep || Stirring;
        _snore.Visible = _asleep && !Stirring;
        _snore.Position = new Vector3(0.3f, 1.3f + Mathf.Sin(t * 1.5f) * 0.12f, 0);
        if (_asleep)
        {
            _body.Scale = Stirring
                ? new Vector3(1.05f, 0.92f + 0.06f * Mathf.Sin(t * 30f), 1.05f) // a grumpy shudder
                : new Vector3(1, 1 + Mathf.Sin(t * 1.8f) * 0.04f, 1);           // breathing
            return;
        }
        _body.Scale = Vector3.One;
        // The wild frogs hop on the spot now and then
        float phase = Mathf.PosMod(t + _hopOffset, 3.5f);
        _body.Position = !Saddled && phase < 0.45f ? Vector3.Up * Mathf.Sin(phase / 0.45f * Mathf.Pi) * 0.5f : Vector3.Zero;
    }

    private void BuildSaddle()
    {
        var leather = new StandardMaterial3D { AlbedoColor = new Color("7A4A2A"), Roughness = 0.8f };
        var cloth = new StandardMaterial3D { AlbedoColor = new Color("B23A3A"), Roughness = 0.9f };
        _body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.75f, 0.06f, 0.7f) }, MaterialOverride = cloth, Position = new Vector3(0, 0.58f, 0.05f) });
        _body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.5f, 0.14f, 0.5f) }, MaterialOverride = leather, Position = new Vector3(0, 0.66f, 0.05f) });
        _body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.02f, 0.05f, 0.1f) }, MaterialOverride = leather, Position = new Vector3(0, 0.4f, 0.05f) });
    }

    private static void Ball(Node parent, Material material, float radius, Vector3 at, Vector3 scale) => parent.AddChild(new MeshInstance3D
    {
        Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 10, Rings = 5 },
        MaterialOverride = material,
        Position = at,
        Scale = scale,
    });
}
