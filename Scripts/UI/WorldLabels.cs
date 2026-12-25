using Godot;

namespace CoopWalk.UI;

/// <summary>
/// The look of text floating in the 3D world, matching the HUD: light text with a dark outline.
/// Tags (fairy names, object weights) keep the same size on screen at any distance and show
/// through walls; signs (greybox hints) are part of the world and fade out when far away, so the
/// screen only shows the hints that are nearby.
/// </summary>
public static class WorldLabels
{
    private const float TagPixelSize = 0.0014f;
    private const float SignFadeStart = 16f;
    private const float SignFadeEnd = 26f;

    /// <summary>A name tag that stays readable at any distance (fairies, carried objects, switches).</summary>
    public static Label3D Tag(int fontSize = 26)
    {
        var label = Base(fontSize, outline: 9);
        label.FixedSize = true;
        label.PixelSize = TagPixelSize;
        label.NoDepthTest = true;
        label.RenderPriority = 1; // above signs when they overlap
        // Tags of far objects are noise; fairies stay tagged (see FairyCharacter)
        label.VisibilityRangeEnd = 40f;
        return label;
    }

    /// <summary>A hidden icon floating just above a tag, same screen size at any distance.</summary>
    public static Sprite3D Icon(Texture2D texture) => new()
    {
        Texture = texture,
        FixedSize = true,
        PixelSize = TagPixelSize / 2,
        Offset = new Vector2(0, 80), // in texture pixels, so the gap to the tag holds at any distance
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        NoDepthTest = true,
        RenderPriority = 1,
        Modulate = UiTheme.Gold,
        Visible = false,
    };

    /// <summary>A hint written in the world, sized in meters, fading out past a few meters.</summary>
    public static Label3D Sign(string text, int fontSize = 40)
    {
        var label = Base(fontSize, outline: 0);
        label.Text = text;
        label.PixelSize = 0.008f;
        StyleSign(label);
        return label;
    }

    /// <summary>Gives a level scene's own Label3D (placed in the editor) the sign look.</summary>
    public static void StyleSign(Label3D label)
    {
        label.Modulate = UiTheme.Cream;
        label.OutlineModulate = new Color(UiTheme.Ink, 0.9f);
        label.OutlineSize = Mathf.Max(8, label.FontSize / 5);
        label.VisibilityRangeEnd = SignFadeEnd;
        label.VisibilityRangeEndMargin = SignFadeEnd - SignFadeStart;
        label.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self;
    }

    private static Label3D Base(int fontSize, int outline) => new()
    {
        Font = UiTheme.Bold,
        FontSize = fontSize,
        OutlineSize = outline,
        OutlineModulate = new Color(UiTheme.Ink, 0.9f),
        Modulate = UiTheme.Cream,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        HorizontalAlignment = HorizontalAlignment.Center,
        LineSpacing = -4f,
    };
}
