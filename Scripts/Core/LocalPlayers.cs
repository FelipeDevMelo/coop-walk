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

    /// <summary>The devices chosen in the menu for the next split-screen game.</summary>
    public DevicePlan DevicePlan { get; } = new();

    /// <summary>Handles unplugged and newly plugged devices; only exists in split-screen.</summary>
    public DeviceHotplug Hotplug { get; private set; }

    /// <summary>The first local player's camera (the only one outside split-screen).</summary>
    public CameraRig Primary => Slots[0].Rig;

    public override void _Ready()
    {
        var controls = new ActionInput();
        var rig = new CameraRig { Name = "CameraRig", Controls = controls };
        AddChild(rig);
        Slots.Add(new LocalSlot { Id = 0, Controls = controls, Rig = rig });
    }

    // The pause menu only takes the mouse back for player 1, but any player may be on keyboard + mouse
    public override void _Notification(int what)
    {
        if (what == NotificationUnpaused && Game.SplitScreen && Slots.Any(s => s.Controls.UsesMouse))
            Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    // Read here and not in the camera rigs: in split-screen those sit inside SubViewports, which only
    // get mouse events over their own rectangle, and the captured mouse rests where the views meet.
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventJoypadButton or InputEventJoypadMotion { AxisValue: > 0.5f or < -0.5f }) ActionInput.LastWasGamepad = true;
        else if (@event is InputEventKey or InputEventMouse) ActionInput.LastWasGamepad = false;

        if (@event is not InputEventMouseMotion motion || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        foreach (var slot in Slots) slot.Rig.MouseLook(motion.Relative);
    }

    public override void _Process(double delta)
    {
        var voice = Game.Voice;
        Primary.Mic = Game.SplitScreen ? MicState.Hidden
            : voice.IsTalking ? MicState.Talking
            : voice.OpenMic ? MicState.Open : MicState.Muted;

        foreach (var slot in Slots)
        {
            slot.Controls.Update();
            Game.Roster.HandleSlotInput(slot);
            Game.Bots.HandleSlotInput(slot);
            Game.Carry.HandleSlotInput(slot);
            Game.Strength.HandleSlotInput(slot, (float)delta);

            var fairy = slot.Rig.Target;
            if (fairy != null)
            {
                Bindings.HintsForPad = slot.Controls.OnGamepad;
                slot.Rig.ContextHint = Game.Strength.HintFor(fairy) ?? Game.Carry.HintFor(fairy) ?? Game.Bots.HintFor(slot) ?? Game.Magic.HintFor(fairy)
                    ?? (slot.Rig.JustSwapped ? Game.Magic.TipFor(fairy) : "");
                slot.Rig.Aiming = Game.Strength.CanThrow(fairy);
            }
        }
    }

    /// <summary>
    /// Replaces the single camera with one viewport per player (2 side by side, 3 or 4 in a 2x2 grid),
    /// with the devices of <see cref="DevicePlan"/>. Returns whether anyone uses keyboard + mouse.
    /// </summary>
    public bool SetupSplitScreen(int players)
    {
        var devices = DevicePlan.Resolve(players, InputSetup.Gamepads());

        Primary.QueueFree();
        Slots.Clear();

        var layer = new CanvasLayer { Name = "SplitScreen", Layer = -1 };
        AddChild(layer);
        var gaps = new ColorRect { Color = UiTheme.Ink }; // shows as the lines between the views
        gaps.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(gaps);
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

            var controls = devices[i].CreateInput();
            var rig = new CameraRig { Name = "CameraRig", Controls = controls, PlayerLabel = Label(i, controls) };
            viewport.AddChild(rig);
            Slots.Add(new LocalSlot { Id = i + 1, Controls = controls, Device = devices[i], Rig = rig });
        }
        if (players == 3)
        {
            // Fill the fourth quarter so the layout stays a clean 2x2 grid
            grid.AddChild(new ColorRect
            {
                Color = UiTheme.Ink,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            });
        }

        Hotplug = new DeviceHotplug { Name = "Hotplug", Locals = this };
        AddChild(Hotplug);
        Hotplug.Seat(devices);

        GD.Print($"Split-screen started: {string.Join(", ", devices.Select((d, i) => $"P{i + 1} {d.Name}"))}");
        return devices.Any(d => d.IsKeyboard);
    }

    /// <summary>Gives a split-screen player a device (or none) and the notice to show in their view.</summary>
    public void SetDevice(int player, InputDevice device, string notice)
    {
        var slot = Slots[player];
        slot.Rig.DeviceNotice = notice;
        if (slot.Device == device) return;

        var controls = device.CreateInput();
        controls.Prime();
        slot.Device = device;
        slot.Controls = slot.Rig.Controls = controls;
        slot.Rig.PlayerLabel = Label(player, controls);
        Game.Roster.UpdateRoles(); // the fairy holds a reference to its player's controls
        if (device.IsKeyboard) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    private static string Label(int player, PlayerInput controls) => $"P{player + 1}: {controls.DeviceName}";
}
