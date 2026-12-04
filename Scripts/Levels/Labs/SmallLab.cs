using Godot;

namespace CoopWalk.Levels.Labs;

/// <summary>Playground for the Small fairy: the frog mount, small gaps and her very short flight.</summary>
public partial class SmallLab : FairyLab
{
    public override void _Ready()
    {
        BuildBase("Small lab", "talk, ride, squeeze through", pitNorth: -14, pitSouth: -6);

        AddChild(new AnimalMount { Name = "FrogLedge", Position = new Vector3(-12, 0, 8) });
        Box("FrogLedge4", new Vector3(-12, 2.25f, 0), new Vector3(5, 4.5f, 4), Block);
        Sign("1. Ride the frog and leap onto the 4.5 m ledge", new Vector3(-12, 6, 2));

        AddChild(new AnimalMount { Name = "FrogPit", Position = new Vector3(0, 0, 2) });
        Sign("2. Leap the 8 m pit on the frog", new Vector3(0, 3, -6));

        // A tunnel too low for the others, and for Small while mounted
        Box("TunnelRoof", new Vector3(9, 1.55f, 4), new Vector3(3, 0.5f, 6), Wall);
        Box("TunnelWallL", new Vector3(7.25f, 0.65f, 4), new Vector3(0.5f, 1.3f, 6), Wall);
        Box("TunnelWallR", new Vector3(10.75f, 0.65f, 4), new Vector3(0.5f, 1.3f, 6), Wall);
        Sign("3. On foot only: the low tunnel", new Vector3(9, 2.8f, 7.5f));

        // A caged flower behind a low gap opens the gate beside it
        var c = new Vector3(15, 0, -1);
        Box("CageN", c + new Vector3(0, 1.25f, -1.4f), new Vector3(3, 2.5f, 0.2f), Wall);
        Box("CageS", c + new Vector3(0, 1.875f, 1.4f), new Vector3(3, 1.25f, 0.2f), Wall);
        Box("CageW", c + new Vector3(-1.4f, 1.25f, 0), new Vector3(0.2f, 2.5f, 3), Wall);
        Box("CageE", c + new Vector3(1.4f, 1.25f, 0), new Vector3(0.2f, 2.5f, 3), Wall);
        Box("CageRoof", c + new Vector3(0, 2.6f, 0), new Vector3(3, 0.2f, 3), Wall);
        AddChild(new FlowerSwitch { Name = "LabFlower", Position = c + new Vector3(0, 0.6f, 0) });
        Gate("FlowerGate", new Vector3(15, 0, -4.5f), "../LabFlower");
        Sign("4. Squeeze in and pollinate the flower", c + new Vector3(0, 3.6f, 0));

        Box("StepLow", new Vector3(-5, 1f, 8), new Vector3(2.5f, 2, 2.5f), Block);
        Box("StepHigh", new Vector3(-5, 1.75f, 4), new Vector3(2.5f, 3.5f, 2.5f), Block);
        Sign("5. Short flight: 2 m yes, 3.5 m no", new Vector3(-5, 5, 7));
    }
}
