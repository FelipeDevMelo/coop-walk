using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk;

/// <summary>
/// A heavy object (stone, boulder) that fairies can carry together.
/// Each carrier adds her strength (Heavy 3, others 1); the object lifts only when the total
/// reaches its weight. The host simulates it and replicates its position.
/// </summary>
public partial class HeavyObject : CharacterBody3D
{
    private const float Gravity = 20f;
    private const float FollowGain = 12f;
    private const float MaxSpeed = 10f;
    private const float LiftHeight = 0.3f;

    public string DisplayName { get; set; } = "Stone";
    public int Weight { get; set; } = 3;
    public float Size { get; set; } = 1.2f;

    /// <summary>True on the host, which runs the physics.</summary>
    public bool Simulate { get; set; }

    public List<Player> Carriers { get; } = new();
    public int Strength => Carriers.Sum(c => c.Stats.Strength);
    public bool IsLifted => Carriers.Count > 0 && Strength >= Weight;

    private Label3D _tag;
    private bool _wasLifted;

    public override void _Ready()
    {
        var size = Vector3.One * Size;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        float shade = Weight > 3 ? 0.35f : 0.55f;
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(shade, shade, shade * 1.05f) },
        });

        _tag = new Label3D
        {
            PixelSize = 0.01f,
            FontSize = 44,
            Position = new Vector3(0, Size / 2 + 0.5f, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
        };
        AddChild(_tag);
        UpdateTag();

        var config = new SceneReplicationConfig();
        config.AddProperty(":position");
        config.PropertySetReplicationMode(":position", SceneReplicationConfig.ReplicationMode.Always);
        AddChild(new MultiplayerSynchronizer { Name = "Sync", ReplicationConfig = config });
    }

    /// <summary>Applied on every peer, so collisions between carrier and object are ignored everywhere.</summary>
    public void AddCarrier(Player fairy)
    {
        if (Carriers.Contains(fairy)) return;
        Carriers.Add(fairy);
        AddCollisionExceptionWith(fairy);
        fairy.AddCollisionExceptionWith(this);
        UpdateTag();
    }

    public void RemoveCarrier(Player fairy)
    {
        if (!Carriers.Remove(fairy)) return;
        RemoveCollisionExceptionWith(fairy);
        fairy.RemoveCollisionExceptionWith(this);
        UpdateTag();
    }

    private void UpdateTag()
    {
        if (_tag == null) return;
        if (Carriers.Count == 0)
        {
            _tag.Text = $"{DisplayName}\nweight {Weight}";
            _tag.Modulate = Colors.White;
        }
        else
        {
            _tag.Text = $"{DisplayName}\nstrength {Strength}/{Weight}";
            _tag.Modulate = IsLifted ? Colors.LimeGreen : Colors.Orange;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Simulate) return;
        float dt = (float)delta;

        Vector3 vel;
        if (IsLifted)
        {
            // Float in front of the carriers, slightly off the ground
            var target = Vector3.Zero;
            float groundY = 0;
            foreach (var c in Carriers)
            {
                target += c.GlobalPosition + c.Forward * (c.Radius + Size / 2 + 0.15f);
                groundY += c.GlobalPosition.Y;
            }
            target /= Carriers.Count;
            target.Y = groundY / Carriers.Count + Size / 2 + LiftHeight;
            vel = ((target - GlobalPosition) * FollowGain).LimitLength(MaxSpeed);
        }
        else
        {
            vel = new Vector3(0, Velocity.Y - Gravity * dt, 0);
        }
        Velocity = vel;
        MoveAndSlide();

        if (IsLifted != _wasLifted)
        {
            _wasLifted = IsLifted;
            GD.Print($"{DisplayName} {(IsLifted ? "lifted" : "dropped")}");
        }
    }
}
