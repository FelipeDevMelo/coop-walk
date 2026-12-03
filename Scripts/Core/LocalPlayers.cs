using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Core;

/// <summary>
/// The players sitting at this machine. Online and single-player there is one slot driven by
/// every device; in split-screen there are up to four, each with a device, a viewport and a camera.
/// Every frame it reads each slot's controls and forwards swap, bot and grab requests.
/// </summary>
public partial class LocalPlayers : Node
{
    public Game Game { get; set; }

    public List<LocalSlot> Slots { get; } = new();

    /// <summary>The first local player's camera (the only one outside split-screen).</summary>
    public CameraRig Primary => Slots[0].Rig;

    public override void _Ready()
    {
        var controls = new ActionInput();
        var rig = new CameraRig { Name = "CameraRig", Controls = controls };
        AddChild(rig);
        Slots.Add(new LocalSlot { Id = 0, Controls = controls, Rig = rig });
    }

    public override void _Process(double delta)
    {
        var voice = Game.Voice;
        Primary.MicTalking = voice.IsTalking;
        Primary.MicStatus = Game.SplitScreen ? "" : voice.IsTalking
            ? "Mic: talking"
            : voice.OpenMic ? "Mic: open (M / D-pad left to switch to push-to-talk)" : "Mic: hold T / L3 to talk (M: open mic)";

        foreach (var slot in Slots)
        {
            slot.Controls.Update();
            Game.Roster.HandleSlotInput(slot);
            Game.Carry.HandleSlotInput(slot);
            Game.Strength.HandleSlotInput(slot, (float)delta);

            var fairy = slot.Rig.Target;
            if (fairy != null)
            {
                slot.Rig.ContextHint = Game.Strength.HintFor(fairy) ?? Game.Carry.HintFor(fairy) ?? Game.Magic.HintFor(fairy);
                slot.Rig.Aiming = Game.Strength.CanThrow(fairy);
            }
        }
    }

    /// <summary>
    /// Replaces the single camera with one viewport per player (2 side by side, 3 or 4 in a 2x2 grid).
    /// Devices: all gamepads if there are enough, otherwise keyboard + mouse for player 1.
    /// Returns whether player 1 uses keyboard + mouse.
    /// </summary>
    public bool SetupSplitScreen(int players)
    {
        var pads = Input.GetConnectedJoypads();
        var devices = new List<PlayerInput>();
        bool keyboardFirst = pads.Count < players;
        if (keyboardFirst) devices.Add(new KeyboardMouseInput());
        foreach (var pad in pads)
            if (devices.Count < players) devices.Add(new JoypadInput(pad));
        while (devices.Count < players) devices.Add(new NoInput());

        Primary.QueueFree();
        Slots.Clear();

        var layer = new CanvasLayer { Name = "SplitScreen", Layer = -1 };
        AddChild(layer);
        var grid = new GridContainer { Columns = players == 1 ? 1 : 2 };
        grid.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        layer.AddChild(grid);

        for (int i = 0; i < players; i++)
        {
            var container = new SubViewportContainer
            {
                Stretch = true,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            };
            grid.AddChild(container);
            var viewport = new SubViewport { Name = $"Player{i + 1}View", AudioListenerEnable3D = i == 0 };
            container.AddChild(viewport);

            var rig = new CameraRig { Name = "CameraRig", Controls = devices[i], PlayerLabel = $"P{i + 1}: {devices[i].DeviceName}" };
            viewport.AddChild(rig);
            Slots.Add(new LocalSlot { Id = i + 1, Controls = devices[i], Rig = rig });
        }
        if (players == 3)
        {
            // Fill the fourth quarter so the layout stays a clean 2x2 grid
            grid.AddChild(new ColorRect
            {
                Color = new Color(0.08f, 0.1f, 0.08f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            });
        }

        GD.Print($"Split-screen started: {string.Join(", ", devices.Select((d, i) => $"P{i + 1} {d.DeviceName}"))}");
        return keyboardFirst;
    }
}
