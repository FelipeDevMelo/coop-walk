using Godot;

namespace CoopWalk.Levels.Labs;

/// <summary>Playground for the Swift fairy: wall branches, ground elevators and the air dash.</summary>
public partial class SwiftLab : FairyLab
{
    public override void _Ready()
    {
        BuildBase("Swift lab", "grow, hold, dash", pitNorth: -18, pitSouth: -6);

        // Three marks climbing a wall to a ledge: one friend at a time climbs what she holds
        Box("BranchWall", new Vector3(-12, 4, -0.25f), new Vector3(10, 8, 0.5f), Wall);
        for (int i = 0; i < 3; i++)
            AddChild(new GrowBranch { Name = $"Step{i}", Position = new Vector3(-15 + i * 3, 1.8f + i * 1.8f, 0) });
        Box("BranchLedge", new Vector3(-5.5f, 3.2f, 1), new Vector3(2.5f, 6.4f, 2.5f), Block);
        Sign("1. Hold a golden mark: the branch lasts while you hold", new Vector3(-12, 9, 0.5f));

        AddChild(new GrowPlant { Name = "Elevator", Position = new Vector3(8, 0, 2) });
        Box("ElevatorLedge", new Vector3(11, 2.5f, 2), new Vector3(3, 5, 3), Block);
        Sign("2. Hold the seed while a friend rides up", new Vector3(8, 7, 2));

        // Marks on two pillars in the pit make stepping stones for the others
        Box("PitPillarA", new Vector3(-8, -3, -9.25f), new Vector3(2.5f, 6, 0.5f), Wall);
        AddChild(new GrowBranch { Name = "BridgeA", Position = new Vector3(-8, -0.15f, -9.5f), Size = new Vector3(2, 0.3f, 3), RotationDegrees = new Vector3(0, 180, 0) });
        Sign("3. Hold a step over the pit for a friend", new Vector3(-8, 2.6f, -6));

        Sign($"4. Jump, then dash across ({Bindings.HintBoth(InputSetup.Throw)})", new Vector3(4, 2.6f, -6));
    }
}
