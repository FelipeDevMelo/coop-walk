using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Core;

/// <summary>
/// The players sitting at this machine, online or not. A player alone is driven by every device; from
/// two to four, each has a device, a view and a camera. Players come and go through <see cref="CouchPlayers"/>.
/// Every frame it reads each slot's controls and forwards swap, bot and grab requests.
/// </summary>
public partial class LocalPlayers : Node
{
    public Game Game { get; set; }

    /// <summary>In seat order. The first one is always there.</summary>
    public List<LocalSlot> Slots { get; } = new();

    public bool IsSplit => Slots.Count > 1;

    /// <summary>The devices chosen in the menu for the next game with several players here.</summary>
    public DevicePlan DevicePlan { get; } = new();

    /// <summary>Handles unplugged and newly plugged devices.</summary>
    public DeviceHotplug Hotplug { get; private set; }

    /// <summary>The first local player's camera (the only one outside split-screen).</summary>
    public CameraRig Primary => Slots[0].Rig;

    private readonly SplitViews _views = new() { Name = "Views" };

    public override void _Ready()
    {
        AddChild(_views);
        var controls = new ActionInput();
        Slots.Add(new LocalSlot { Controls = controls, Rig = new CameraRig { Name = "CameraRig", Controls = controls } });
        _views.Show(Slots);
        Hotplug = new DeviceHotplug { Name = "Hotplug", Locals = this };
        AddChild(Hotplug);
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
        // One microphone per machine, heard from its first player's fairy
        var voice = Game.Voice;
        Primary.Mic = Game.Offline ? MicState.Hidden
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
                slot.Rig.Aiming = Game.Strength.CanThrow(fairy) || fairy.Riding >= 0; // the throw, or the frog's tongue
            }
        }
    }

    // ---------------------------------------------------------------- coming and going

    /// <summary>
    /// Opens a view for a friend at this machine. When the first player was alone until now, they keep
    /// only <paramref name="firstDevice"/>.
    /// </summary>
    public void Add(int seat, InputDevice device, InputDevice firstDevice)
    {
        bool wasAlone = !IsSplit;
        var slot = new LocalSlot
        {
            Seat = seat,
            Device = device,
            Controls = device.CreateInput(),
            Rig = new CameraRig { Name = "CameraRig" },
        };
        int index = Slots.FindIndex(s => s.Seat > seat);
        if (index < 0) index = Slots.Count;
        Slots.Insert(index, slot);
        Dress(slot);
        // Starts by looking the same way as the first player
        slot.Rig.SetLook(Primary.Yaw, Primary.Pitch);
        _views.Show(Slots);

        if (wasAlone)
        {
            Slots[0].Device = firstDevice;
            Slots[0].Controls = firstDevice.CreateInput();
            Dress(Slots[0]);
            Hotplug.Seat(Slots.Select(s => s.Device).ToList());
        }
        else Hotplug.Insert(index, device);
        if (Slots.Any(s => s.Controls.UsesMouse) && !PlayerInput.Suspended) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    /// <summary>Closes a friend's view. The last player left is driven by every device again.</summary>
    public void Remove(int seat)
    {
        int index = Slots.FindIndex(s => s.Seat == seat);
        if (index <= 0) return; // the first player leaves by leaving the game
        var slot = Slots[index];
        slot.Rig.SetTarget(null);
        Slots.RemoveAt(index);
        Hotplug.RemoveAt(index);
        if (!IsSplit)
        {
            Hotplug.Clear();
            Slots[0].Controls = new ActionInput();
            Dress(Slots[0]);
        }
        slot.Rig.GetParent().RemoveChild(slot.Rig);
        slot.Rig.QueueFree();
        _views.Show(Slots);
        Game.Roster.UpdateRoles();
    }

    /// <summary>Gives a split-screen player (index in <see cref="Slots"/>) a device, or none, and the notice to show in their view.</summary>
    public void SetDevice(int index, InputDevice device, string notice)
    {
        var slot = Slots[index];
        slot.Rig.DeviceNotice = notice;
        if (slot.Device == device) return;

        slot.Device = device;
        slot.Controls = device.CreateInput();
        Dress(slot);
        Game.Roster.UpdateRoles(); // the fairy holds a reference to its player's controls
        if (device.IsKeyboard) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    /// <summary>Hands the slot's controls to its view.</summary>
    private void Dress(LocalSlot slot)
    {
        slot.Controls.Prime(); // the button pressed to join is not a jump
        slot.Rig.Controls = slot.Controls;
        slot.Rig.PlayerLabel = IsSplit ? $"P{slot.Seat + 1}: {slot.Controls.DeviceName}" : "";
        if (!IsSplit) slot.Rig.DeviceNotice = "";
    }
}
