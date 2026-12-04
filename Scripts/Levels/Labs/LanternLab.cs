using Godot;

namespace CoopWalk.Levels.Labs;

/// <summary>Playground for the Lantern fairy: hidden platforms, wall clues, chests and moths.</summary>
public partial class LanternLab : FairyLab
{
    public override void _Ready()
    {
        BuildBase("Lantern lab", "shine and look closer", pitNorth: -18, pitSouth: -6);
        // Darker than the other labs, so the light matters
        Environment.BackgroundColor = new Color(0.07f, 0.08f, 0.16f);
        Environment.AmbientLightEnergy = 0.12f;
        GetNode<DirectionalLight3D>("Sun").LightEnergy = 0.2f;

        for (int i = 0; i < 4; i++)
            AddChild(new HiddenPlatform { Name = $"Bridge{i}", Position = new Vector3(0, -0.15f, -7.5f - i * 3) });
        Sign("1. Cross the hidden bridge", new Vector3(0, 2.8f, -5));

        Box("ClueWall", new Vector3(-12, 2, -2), new Vector3(10, 4, 0.5f), Wall);
        string[] clues = { "3", "1", "4" };
        for (int i = 0; i < clues.Length; i++)
            AddChild(new LightClue { Name = $"Clue{i}", Text = clues[i], Position = new Vector3(-15 + i * 3, 2, -1.7f) });
        Sign("2. Numbers only her light shows", new Vector3(-12, 5, -2));

        AddChild(new LightChest { Name = "ChestA", Position = new Vector3(11, 0, 6) });
        AddChild(new LightChest { Name = "ChestB", Position = new Vector3(16, 0, 0) });
        Sign("3. Chests stay once found", new Vector3(13, 3, 4));

        AddChild(new LightMoth { Name = "Moth", Position = new Vector3(14, 2, -26) });
        AddChild(new LightChest { Name = "ChestMoth", Position = new Vector3(14, 0, -30) });
        Sign("4. The moth hunts the light", new Vector3(12, 3.5f, -20));
    }
}
