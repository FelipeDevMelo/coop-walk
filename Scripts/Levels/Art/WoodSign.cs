using Godot;

namespace CoopWalk.Levels.Art;

/// <summary>
/// Hints that belong to the world: words painted on a wooden board facing +Z (where players come
/// from), and a round carved medallion with a fairy's emblem to say "this one is hers".
/// </summary>
public static class WoodSign
{
    private const float PixelSize = 0.006f;
    private const int FontSize = 40;
    private const float FarPixelSize = 0.011f; // level scene hints are read across a canyon

    private static readonly StandardMaterial3D Board = new() { AlbedoColor = new Color("5A3D26"), Roughness = 1f };
    private static readonly StandardMaterial3D Post = new() { AlbedoColor = new Color("3A281B"), Roughness = 1f };

    /// <summary>A board centred on its origin. With <paramref name="postDown"/> it stands on two posts.</summary>
    public static Node3D Create(string text, float postDown = 0)
    {
        var sign = new Node3D();
        var size = Measure(text);
        sign.AddChild(Box(new Vector3(size.X, size.Y, 0.1f), Vector3.Zero, Board));
        sign.AddChild(Box(new Vector3(size.X + 0.12f, 0.1f, 0.14f), new Vector3(0, size.Y / 2, 0), Post));
        sign.AddChild(Box(new Vector3(size.X + 0.12f, 0.1f, 0.14f), new Vector3(0, -size.Y / 2, 0), Post));
        if (postDown > 0)
            foreach (float side in new[] { -1f, 1f })
                sign.AddChild(Box(new Vector3(0.12f, postDown, 0.12f),
                    new Vector3(side * (size.X / 2 - 0.15f), -postDown / 2, -0.07f), Post));
        var label = Paint(new Label3D { Text = text });
        label.Position = new Vector3(0, 0, 0.1f); // clear of the outlines ToonWorld draws round the boards
        sign.AddChild(label);
        return sign;
    }

    /// <summary>Turns a Label3D placed in a level scene into a painted board.</summary>
    public static void Frame(Label3D label)
    {
        var size = Measure(label.Text, FarPixelSize);
        Paint(label);
        label.PixelSize = FarPixelSize;
        label.AddChild(Box(new Vector3(size.X, size.Y, 0.1f), new Vector3(0, 0, -0.07f), Board));
        label.AddChild(Box(new Vector3(size.X + 0.12f, 0.1f, 0.14f), new Vector3(0, size.Y / 2, -0.07f), Post));
        label.AddChild(Box(new Vector3(size.X + 0.12f, 0.1f, 0.14f), new Vector3(0, -size.Y / 2, -0.07f), Post));
    }

    /// <summary>A medallion with a fairy's emblem, readable from every side.</summary>
    public static Node3D Mark(FairyType fairy, float diameter = 0.55f)
    {
        var mark = new Node3D();
        var texture = GameArt.Emblem(fairy);
        mark.AddChild(new Sprite3D
        {
            Texture = texture,
            PixelSize = diameter / texture.GetWidth(),
            Billboard = BaseMaterial3D.BillboardModeEnum.FixedY,
            Shaded = false,
        });
        return mark;
    }

    private static Label3D Paint(Label3D label)
    {
        label.Billboard = BaseMaterial3D.BillboardModeEnum.Disabled;
        label.FontSize = FontSize;
        label.PixelSize = PixelSize;
        label.Modulate = new Color("F3E3C0");
        label.OutlineSize = 6;
        label.OutlineModulate = new Color("2A1B10");
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VisibilityRangeEnd = 0;
        label.DoubleSided = false;
        return label;
    }

    private static Vector2 Measure(string text, float pixel = PixelSize)
    {
        var lines = text.Split('\n');
        float width = 0;
        // The label translates itself, so the board must fit the longest language
        foreach (var version in Core.Loc.Versions(text))
            foreach (var line in version.Split('\n'))
                width = Mathf.Max(width, ThemeDB.FallbackFont.GetStringSize(line, fontSize: FontSize).X);
        return new Vector2(width * pixel + 0.35f, lines.Length * FontSize * 1.25f * pixel + 0.25f);
    }

    private static MeshInstance3D Box(Vector3 size, Vector3 at, Material material) =>
        new() { Mesh = new BoxMesh { Size = size }, MaterialOverride = material, Position = at };
}
