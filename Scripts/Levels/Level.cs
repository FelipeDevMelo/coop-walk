using Godot;
using CoopWalk.Levels.Art;

namespace CoopWalk.Levels;

/// <summary>
/// Root of a level scene. Main finds the puzzle elements under it by type, and the fairy
/// spawn point as a child Marker3D named "Spawn". When the area's sprout is collected the
/// level "blooms": the dry palette turns green, showing the forest coming back to life.
/// </summary>
public partial class Level : Node3D
{
    [Export] public string DisplayName { get; set; } = "Level";

    /// <summary>Shown under the name in the banner when the level loads (e.g. "the dry forest").</summary>
    [Export] public string Tagline { get; set; } = "";

    /// <summary>Optional: the material of the dry ground, tinted green when the area is restored.</summary>
    [Export] public StandardMaterial3D GroundMaterial { get; set; }

    /// <summary>Optional: the level's environment; its sky and ambient light turn greener when restored.</summary>
    [Export] public Environment Environment { get; set; }

    [Export] public Color RestoredGround { get; set; } = new(0.38f, 0.62f, 0.3f);
    [Export] public Color RestoredSky { get; set; } = new(0.6f, 0.85f, 0.75f);

    /// <summary>
    /// The height, in world space, under which a fairy or a stone has fallen out of the level: she goes back to
    /// the checkpoint, it to its place. It must lie under every floor that can be walked on and over the pits
    /// (a level that is placed lower in the world, like Level 1 under the hub, moves it with it).
    /// </summary>
    public virtual float FallLimit => -12f;

    /// <summary>The loaded level's <see cref="FallLimit"/>, for the fairies and objects that live outside it.</summary>
    public static float ActiveFallLimit { get; set; } = -12f;

    public Vector3 SpawnPoint => GetNodeOrNull<Node3D>("Spawn")?.GlobalPosition ?? new Vector3(0, 1, 8);

    /// <summary>Whether a position is in the hub, the safe home area with its own music.</summary>
    public virtual bool IsInHub(Vector3 position) => false;

    /// <summary>Whether a position is in the Caatinga, which has its own ambience.</summary>
    public virtual bool IsInCaatinga(Vector3 position) => false;

    /// <summary>
    /// Whether a position is where the land lives again, which has its own music. <paramref name="margin"/>
    /// widens it, so that walking along its edge does not turn the music on and off.
    /// </summary>
    public virtual bool IsAlive(Vector3 position, float margin) => false;

    public override void _Ready()
    {
        // Hints placed in the editor become painted boards; tags (fixed size) style themselves
        foreach (var node in FindChildren("*", nameof(Label3D), true, false))
            if (node is Label3D { FixedSize: false } label) WoodSign.Frame(label);
    }

    /// <summary>Whether the host saves the group's progress here (<see cref="Progress"/>).</summary>
    public virtual bool KeepsProgress => false;

    /// <summary>Plays the "forest blooms again" transition.</summary>
    public virtual void Restore()
    {
        var tween = CreateTween().SetParallel();
        if (GroundMaterial != null)
            tween.TweenProperty(GroundMaterial, "albedo_color", RestoredGround, 3.0);
        if (Environment != null)
        {
            tween.TweenProperty(Environment, "background_color", RestoredSky, 3.0);
            tween.TweenProperty(Environment, "ambient_light_color", RestoredSky, 3.0);
            tween.TweenProperty(Environment, "fog_light_color", RestoredSky, 3.0);
        }
    }
}
