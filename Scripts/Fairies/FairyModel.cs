using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Placeholder low-poly fairy model, built from primitive meshes in the style of humanoid flower
/// creatures: the flower bloom is the head and hair, the body is a stem, the dress is made of petals
/// or leaves, the arms are leaves, and the face has big eyes. Fairy wings on the back.
/// Faces -Z, origin at the feet, unit height about 1.8 (the parent scales it per fairy).
/// Meant to be replaced by real art later.
/// </summary>
public partial class FairyModel : Node3D
{
    public FairyType Fairy { get; set; }

    private Node3D _body;
    private Node3D _wingL;
    private Node3D _wingR;
    private float _flapTime;
    private float _bobTime;

    private static readonly Color Leaf = new(0.32f, 0.62f, 0.3f);
    private static readonly Color DarkLeaf = new(0.2f, 0.42f, 0.2f);

    public override void _Ready()
    {
        _body = new Node3D();
        AddChild(_body);

        switch (Fairy)
        {
            case FairyType.Heavy: BuildHeavy(); break;
            case FairyType.Small: BuildSmall(); break;
            case FairyType.Swift: BuildSwift(); break;
            default: BuildLantern(); break;
        }
    }

    // ------------------------------------------------------------ the four fairies

    /// <summary>Mandacaru cactus: round ribbed body with spines, cactus arms, white night-blooming flower as hair.</summary>
    private void BuildHeavy()
    {
        var cactus = Mat(new Color(0.33f, 0.58f, 0.32f));
        Legs(DarkLeaf, 0.16f);
        // Ribbed barrel body
        Add(new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.36f, Height = 0.85f, RadialSegments = 8, Rings = 1 },
            cactus, new Vector3(0, 0.72f, 0));
        Spines(0.36f, 0.45f, 1.0f, 14);
        // Cactus arms: out, then up
        foreach (float side in new[] { -1f, 1f })
        {
            Add(new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 0.22f, RadialSegments = 6 }, cactus,
                new Vector3(side * 0.42f, 0.85f, 0), new Vector3(0, 0, Mathf.Pi / 2));
            Add(new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.08f, Height = 0.3f, RadialSegments = 6 }, cactus,
                new Vector3(side * 0.52f, 0.98f, 0));
        }
        Face(new Color(0.55f, 0.75f, 0.45f), 1.36f, 0.22f);
        // Mandacaru flower: many long white petals around the head, yellow-green center on top
        // Big upward bloom on top of the head: long white outer petals, a pale pink inner ring
        PetalRing(14, 1.56f, 0.24f, 0.5f, 0.16f, new Color(0.98f, 0.97f, 0.92f), new Color(0.98f, 0.97f, 0.92f), tilt: 0.65f, back: false);
        PetalRing(9, 1.62f, 0.12f, 0.3f, 0.12f, new Color(0.96f, 0.86f, 0.9f), new Color(0.96f, 0.86f, 0.9f), tilt: 1.0f, back: false);
        Add(Sphere(0.09f), Mat(new Color(0.9f, 0.85f, 0.35f)), new Vector3(0, 1.68f, 0.0f));
        Wings(new Color(0.75f, 1f, 0.75f, 0.45f), 1.05f, 0.9f);
    }

    /// <summary>Orchid: slender lilac body, purple petal dress, big orchid petals framing the face.</summary>
    private void BuildSmall()
    {
        var purple = new Color(0.6f, 0.28f, 0.72f);
        var pink = new Color(0.96f, 0.62f, 0.86f);
        Legs(DarkLeaf, 0.1f);
        Skirt(7, 0.62f, 0.44f, purple, pink);
        Torso(new Color(0.9f, 0.82f, 0.95f), 0.13f);
        LeafArms(Leaf, 0.24f);
        Face(new Color(0.96f, 0.9f, 0.97f), 1.38f, 0.19f);
        // Orchid: two big upper petals, two side sepals, a frilled lip behind the chin
        Petal(new Vector3(-0.2f, 1.66f, 0.06f), new Vector3(0.24f, 0.04f, 0.52f), new Vector3(-1.2f, 0, 0.55f), purple);
        Petal(new Vector3(0.2f, 1.66f, 0.06f), new Vector3(0.24f, 0.04f, 0.52f), new Vector3(-1.2f, 0, -0.55f), purple);
        Petal(new Vector3(-0.34f, 1.4f, 0.07f), new Vector3(0.2f, 0.04f, 0.44f), new Vector3(0, 0, 1.4f), pink);
        Petal(new Vector3(0.34f, 1.4f, 0.07f), new Vector3(0.2f, 0.04f, 0.44f), new Vector3(0, 0, -1.4f), pink);
        Petal(new Vector3(0, 1.22f, 0.1f), new Vector3(0.32f, 0.04f, 0.24f), new Vector3(0.3f, 0, 0), pink);
        Add(Sphere(0.06f), Mat(new Color(1f, 0.9f, 0.3f)), new Vector3(0, 1.62f, 0.02f));
        Wings(new Color(0.92f, 0.72f, 1f, 0.45f), 1.08f, 1.05f);
    }

    /// <summary>Golden trumpet tree (ipe-amarelo): slim bark-brown body, yellow petal dress, a crown of trumpet flowers.</summary>
    private void BuildSwift()
    {
        var yellow = new Color(0.98f, 0.78f, 0.1f);
        var light = new Color(1f, 0.92f, 0.45f);
        Legs(new Color(0.4f, 0.28f, 0.18f), 0.1f);
        Skirt(8, 0.62f, 0.4f, yellow, light);
        Torso(new Color(0.55f, 0.4f, 0.25f), 0.12f);
        LeafArms(Leaf, 0.22f);
        Face(new Color(1f, 0.95f, 0.75f), 1.38f, 0.19f);
        // Trumpet flowers swept back like windblown hair
        var trumpet = Mat(yellow);
        for (int i = 0; i < 12; i++)
        {
            // Two layers: a crown on top and a fringe swept back
            bool top = i < 6;
            float a = top ? Mathf.Tau * i / 6f : -1.6f + 3.2f * (i - 6) / 5f;
            var pivot = Pivot(new Vector3(0, top ? 1.6f : 1.46f, 0.04f), new Vector3(0, a, 0));
            pivot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.025f, Height = 0.38f, RadialSegments = 6 },
                MaterialOverride = i % 3 == 0 ? Mat(light) : trumpet,
                Position = new Vector3(0, 0.1f, 0.22f),
                Rotation = new Vector3(top ? 1.2f : 1.9f, 0, 0),
            });
        }
        Wings(new Color(1f, 0.95f, 0.6f, 0.45f), 1.05f, 1f);
    }

    /// <summary>Victoria water lily: pale body, a lily-pad dress, a glowing layered white-and-pink bloom as hair.</summary>
    private void BuildLantern()
    {
        Legs(DarkLeaf, 0.11f);
        // Lily pad dress: a wide disc with an upturned rim, petals underneath
        Skirt(8, 0.62f, 0.4f, new Color(0.96f, 0.94f, 0.96f, 1), new Color(0.98f, 0.7f, 0.82f), glow: true);
        // The lily pad is the hem of the dress
        var pad = Mat(new Color(0.28f, 0.55f, 0.3f));
        Add(new CylinderMesh { TopRadius = 0.58f, BottomRadius = 0.55f, Height = 0.05f, RadialSegments = 12 }, pad, new Vector3(0, 0.46f, 0));
        Torso(new Color(0.88f, 0.96f, 0.9f), 0.13f);
        LeafArms(Leaf, 0.22f);
        Face(new Color(0.98f, 0.97f, 0.97f), 1.38f, 0.19f, glow: true);
        // Water lily bloom: outer white petals, inner pink petals, cupped upward
        PetalRing(12, 1.5f, 0.26f, 0.44f, 0.17f, new Color(0.97f, 0.96f, 0.98f), new Color(0.97f, 0.96f, 0.98f), tilt: 0.5f, back: false, glow: true);
        PetalRing(9, 1.58f, 0.14f, 0.32f, 0.14f, new Color(0.98f, 0.62f, 0.78f), new Color(0.98f, 0.62f, 0.78f), tilt: 0.95f, back: false, glow: true);
        Add(Sphere(0.06f), Mat(new Color(1f, 0.85f, 0.4f), glow: true), new Vector3(0, 1.62f, 0));
        Wings(new Color(0.8f, 1f, 0.95f, 0.5f), 1.08f, 1f);
    }

    // ------------------------------------------------------------ parts

    private void Legs(Color color, float spread)
    {
        var mat = Mat(color);
        foreach (float x in new[] { -spread, spread })
            Add(new CapsuleMesh { Radius = 0.065f, Height = 0.52f, RadialSegments = 6, Rings = 1 }, mat, new Vector3(x, 0.26f, 0));
    }

    private void Torso(Color color, float radius)
    {
        Add(new CapsuleMesh { Radius = radius, Height = 0.5f, RadialSegments = 8, Rings = 2 }, Mat(color), new Vector3(0, 0.98f, 0));
    }

    /// <summary>A dress of petals hanging down and out from the waist.</summary>
    private void Skirt(int count, float waistY, float length, Color petal, Color tip, bool glow = false)
    {
        var a = Mat(petal, glow);
        var b = Mat(tip, glow);
        // Solid bell under the petals, so the body connects to the legs
        Add(new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.3f, Height = 0.46f, RadialSegments = 8, Rings = 1 },
            a, new Vector3(0, 0.64f, 0));
        for (int i = 0; i < count; i++)
        {
            float yaw = Mathf.Tau * i / count;
            var pivot = Pivot(new Vector3(0, waistY + 0.18f, 0), new Vector3(0, yaw, 0));
            pivot.AddChild(new MeshInstance3D
            {
                Mesh = Sphere(0.5f),
                MaterialOverride = i % 2 == 0 ? a : b,
                Scale = new Vector3(0.24f, 0.035f, length),
                Position = new Vector3(0, -length * 0.38f, length * 0.32f),
                Rotation = new Vector3(1.05f, 0, 0),
            });
        }
    }

    /// <summary>Leaf-shaped arms hanging from the shoulders.</summary>
    private void LeafArms(Color color, float shoulder)
    {
        var mat = Mat(color);
        foreach (float side in new[] { -1f, 1f })
        {
            var pivot = Pivot(new Vector3(side * shoulder * 0.6f, 1.12f, 0), new Vector3(0, 0, side * 0.5f));
            pivot.AddChild(new MeshInstance3D
            {
                Mesh = Sphere(0.5f),
                MaterialOverride = mat,
                Scale = new Vector3(0.12f, 0.36f, 0.04f),
                Position = new Vector3(side * 0.05f, -0.16f, 0),
            });
        }
    }

    /// <summary>Round face with big dark eyes and white highlights, looking toward -Z.</summary>
    private void Face(Color color, float y, float radius, bool glow = false)
    {
        Add(Sphere(radius), Mat(color, glow), new Vector3(0, y, 0));
        var eye = Mat(new Color(0.1f, 0.08f, 0.14f));
        var shine = Mat(Colors.White, glow: true);
        foreach (float x in new[] { -0.075f, 0.075f })
        {
            var e = Add(Sphere(0.5f), eye, new Vector3(x, y + 0.01f, -radius * 0.9f));
            e.Scale = new Vector3(0.07f, 0.1f, 0.04f);
            var s = Add(Sphere(0.5f), shine, new Vector3(x + 0.015f, y + 0.035f, -radius * 0.96f));
            s.Scale = new Vector3(0.025f, 0.03f, 0.015f);
        }
    }

    /// <summary>A ring of petals around the head (behind it when <paramref name="back"/> is set).</summary>
    private void PetalRing(int count, float y, float radius, float length, float width, Color a, Color b, float tilt, bool back, bool glow = false)
    {
        var ma = Mat(a, glow);
        var mb = Mat(b, glow);
        for (int i = 0; i < count; i++)
        {
            float yaw = Mathf.Tau * i / count;
            var pivot = Pivot(new Vector3(0, y, back ? 0.06f : 0), new Vector3(0, yaw, 0));
            pivot.AddChild(new MeshInstance3D
            {
                Mesh = Sphere(0.5f),
                MaterialOverride = i % 2 == 0 ? ma : mb,
                Scale = new Vector3(width, 0.03f, length),
                Position = new Vector3(0, Mathf.Sin(tilt) * length * 0.4f, radius * 0.5f + length * 0.35f),
                Rotation = new Vector3(-tilt, 0, 0),
            });
        }
    }

    private void Petal(Vector3 pos, Vector3 size, Vector3 rot, Color color)
    {
        var p = Add(Sphere(0.5f), Mat(color), pos, rot);
        p.Scale = size;
    }

    private void Spines(float radius, float yMin, float yMax, int count)
    {
        var mat = Mat(new Color(0.96f, 0.94f, 0.82f));
        for (int i = 0; i < count; i++)
        {
            float yaw = Mathf.Tau * i / count + (i % 2) * 0.2f;
            float y = Mathf.Lerp(yMin, yMax, (i % 3) / 2f);
            Add(new BoxMesh { Size = new Vector3(0.015f, 0.015f, 0.12f) }, mat,
                new Vector3(Mathf.Sin(yaw) * radius, y, Mathf.Cos(yaw) * radius), new Vector3(0, yaw, 0));
        }
    }

    private void Wings(Color color, float y, float size)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = color,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(color.R, color.G, color.B),
            EmissionEnergyMultiplier = 0.3f,
        };
        _wingL = Wing(mat, -1, y, size);
        _wingR = Wing(mat, 1, y, size);
    }

    private Node3D Wing(StandardMaterial3D mat, float side, float y, float size)
    {
        var pivot = Pivot(new Vector3(side * 0.05f, y, 0.16f), Vector3.Zero);
        // Upper and lower wing, as thin ellipses
        pivot.AddChild(new MeshInstance3D
        {
            Mesh = Sphere(0.5f), MaterialOverride = mat,
            Scale = new Vector3(0.56f, 0.34f, 0.01f) * size,
            Position = new Vector3(side * 0.28f, 0.14f, 0) * size,
            Rotation = new Vector3(0, 0, side * 0.35f),
        });
        pivot.AddChild(new MeshInstance3D
        {
            Mesh = Sphere(0.5f), MaterialOverride = mat,
            Scale = new Vector3(0.36f, 0.22f, 0.01f) * size,
            Position = new Vector3(side * 0.18f, -0.14f, 0) * size,
            Rotation = new Vector3(0, 0, -side * 0.3f),
        });
        return pivot;
    }

    // ------------------------------------------------------------ animation

    /// <summary>Flap faster when airborne; bob gently when walking.</summary>
    public void Animate(float delta, bool airborne, float horizontalSpeed)
    {
        if (_wingL == null) return;
        _flapTime += delta * (airborne ? 22f : 6f);
        float flap = Mathf.Sin(_flapTime) * (airborne ? 0.9f : 0.35f);
        _wingL.Rotation = new Vector3(0, -0.5f + flap, 0);
        _wingR.Rotation = new Vector3(0, 0.5f - flap, 0);

        _bobTime += delta * (2f + horizontalSpeed * 1.5f);
        float bob = airborne ? 0f : Mathf.Abs(Mathf.Sin(_bobTime)) * Mathf.Min(horizontalSpeed, 6f) * 0.012f;
        _body.Position = new Vector3(0, bob, 0);
    }

    // ------------------------------------------------------------ helpers

    private static SphereMesh Sphere(float radius) =>
        new() { Radius = radius, Height = radius * 2, RadialSegments = 8, Rings = 5 };

    private Node3D Pivot(Vector3 pos, Vector3 rot)
    {
        var pivot = new Node3D { Position = pos, Rotation = rot };
        _body.AddChild(pivot);
        return pivot;
    }

    private MeshInstance3D Add(Mesh mesh, Material mat, Vector3 pos, Vector3? rot = null)
    {
        var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = pos, Rotation = rot ?? Vector3.Zero };
        _body.AddChild(m);
        return m;
    }

    private static StandardMaterial3D Mat(Color c, bool glow = false)
    {
        var m = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.85f };
        if (glow)
        {
            m.EmissionEnabled = true;
            m.Emission = c;
            m.EmissionEnergyMultiplier = 0.6f;
        }
        return m;
    }
}
