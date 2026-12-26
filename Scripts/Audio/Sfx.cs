using Godot;
using System;
using System.Collections.Generic;

namespace CoopWalk.Audio;

/// <summary>
/// Sound effects of the world and the area ambience. Every state worth hearing is already known on
/// every peer (replicated, or computed from replicated positions), so this only watches the level for
/// changes and plays the matching sound locally: nothing goes over the network.
/// </summary>
public partial class Sfx : Node
{
    // A level's first moments (and a late joiner's catch-up state) settle without making noise
    private const float SettleSeconds = 1f;
    private const float AmbienceFadeSeconds = 2f;
    private const float AmbienceVolumeDb = -12f;

    public Game Game { get; set; }

    private sealed class Watch
    {
        public Func<bool> State;
        public bool Last;
        public Action OnRise;
    }

    private readonly List<Watch> _watches = new();
    private readonly Dictionary<string, AudioStream> _streams = new();
    private Level _level;
    private float _settle;
    private AudioStreamPlayer _ambience;
    private float _ambienceFade;
    private bool _ambienceWanted;
    // Same as Music: headless runs only log what would have played
    private readonly bool _silent = DisplayServer.GetName() == "headless";

    public override void _Ready()
    {
        var stream = GD.Load<AudioStreamOggVorbis>("res://Assets/Sfx/ambience_caatinga.ogg");
        stream.Loop = true;
        _ambience = new AudioStreamPlayer { Name = "Ambience", Stream = stream };
        AddChild(_ambience);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var level = Game.Levels.Current;
        if (level != _level)
        {
            _level = level;
            _watches.Clear();
            _settle = SettleSeconds;
            if (level != null)
            {
                Collect(level);
                var lantern = Game.Roster[FairyType.Lantern];
                At(lantern, "lantern", () => lantern.MagicActive);
                var small = Game.Roster[FairyType.Small];
                At(small, "tongue", () => small.TongueTip != null || small.MagicActive && small.Riding >= 0);
            }
        }

        _settle -= dt;
        foreach (var watch in _watches)
        {
            bool now = watch.State();
            if (now && !watch.Last && _settle <= 0f) watch.OnRise();
            watch.Last = now;
        }
        StepAmbience(dt);
    }

    private void Collect(Node node)
    {
        switch (node)
        {
            case Door door:
                At(door, "door", () => door.Open);
                At(door, "door", () => !door.Open);
                break;
            case PressurePlate plate: At(plate, "plate", () => plate.IsActive); break;
            case Jar jar: At(jar, "jar", () => jar.Broken); break;
            case PullRope rope: At(rope, "rope", () => rope.Pull > 0.05f); break;
            case GrowPlant plant: At(plant, "grow", () => plant.Height > 0.3f); break;
            case GrowBranch branch: At(branch, "grow", () => branch.Extension > 0.05f); break;
            case HiddenPlatform platform: At(platform, "reveal", () => platform.Revealed); break;
            case LightChest chest: At(chest, "chest", () => chest.Found); break;
            case Checkpoint checkpoint: At(checkpoint, "checkpoint", () => checkpoint.Activated); break;
            case Sprout sprout: Everywhere("sprout", () => sprout.IsCollected); break;
            case HealingZone zone: At(zone, "bloom", () => zone.Healed); break;
            case PlantingSpot spot: Everywhere("bloom", () => spot.Planted); break;
            case NightFlower flower:
                At(flower, "grow", () => flower.Calls);
                At(flower, "reveal", () => flower.Pollinated);
                break;
            case SpineFruit fruit:
                At(fruit, "chest", () => fruit.Stage >= SpineFruit.Stages.WithSmall);
                Everywhere("bloom", () => fruit.Eaten);
                break;
            case SeedBed bed: At(bed, "bloom", () => bed.Planted); break;
            case TreasureChest treasure: At(treasure, "chest", () => treasure.Opened); break;
            case Gourd gourd:
                At(gourd, "jar", () => gourd.Broken);
                At(gourd, "splash", () => gourd.Broken);
                break;
            case AnimalMount mount:
                At(mount, "croak", () => !mount.Asleep);
                At(mount, "croak", () => mount.Stirring);
                break;
            case SwingBridge bridge:
                At(bridge, "rope", () => bridge.Drop < 0.95f);
                At(bridge, "drop", () => bridge.Drop > 0.99f);
                At(bridge, "door", () => bridge.Locked);
                break;
            case HeavyObject heavy:
                At(heavy, "lift", () => heavy.IsLifted);
                At(heavy, "drop", () => !heavy.IsLifted);
                break;
        }
        foreach (var child in node.GetChildren()) Collect(child);
    }

    private void At(Node3D source, string name, Func<bool> state) =>
        Add(state, () => Play(name, source));

    private void Everywhere(string name, Func<bool> state) => Add(state, () => Play(name, null));

    private void Add(Func<bool> state, Action onRise) =>
        _watches.Add(new Watch { State = state, Last = state(), OnRise = onRise });

    /// <summary>A sound from something in the world (a fairy's jump), <paramref name="volumeDb"/> below or above its file.</summary>
    public void PlayAt(string name, Node3D source, float volumeDb = 0f) => Play(name, source, volumeDb);

    /// <summary>Plays once, from <paramref name="source"/> in the world or flat when it is null.</summary>
    private void Play(string name, Node3D source, float volumeDb = 0f)
    {
        GD.Print($"Sfx: {name}");
        if (_silent) return;
        if (!_streams.TryGetValue(name, out var stream))
            _streams[name] = stream = GD.Load<AudioStream>($"res://Assets/Sfx/{name}.ogg");
        float pitch = (float)GD.RandRange(0.95, 1.05);
        if (source == null)
        {
            var flat = new AudioStreamPlayer { Stream = stream, VolumeDb = volumeDb };
            AddChild(flat);
            flat.Finished += flat.QueueFree;
            flat.Play();
            return;
        }
        var player = new AudioStreamPlayer3D { Stream = stream, PitchScale = pitch, VolumeDb = volumeDb, UnitSize = 8f, MaxDistance = 45f };
        AddChild(player);
        player.GlobalPosition = source.GlobalPosition;
        player.Finished += player.QueueFree;
        player.Play();
    }

    private void StepAmbience(float dt)
    {
        bool wanted = WantsAmbience();
        if (wanted != _ambienceWanted)
        {
            _ambienceWanted = wanted;
            GD.Print($"Ambience: {(wanted ? "caatinga" : "off")}");
        }
        _ambienceFade = Mathf.MoveToward(_ambienceFade, wanted ? 1f : 0f, dt / AmbienceFadeSeconds);
        if (_ambienceFade <= 0f)
        {
            if (_ambience.Playing) _ambience.Stop();
            return;
        }
        _ambience.VolumeDb = AmbienceVolumeDb + Mathf.LinearToDb(_ambienceFade);
        if (!_silent && !_ambience.Playing) _ambience.Play();
    }

    private bool WantsAmbience()
    {
        if (_level == null || Game.Menu.IsOpen) return false;
        foreach (var slot in Game.Locals.Slots)
            if (slot.Rig.Target is { } fairy && _level.IsInCaatinga(fairy.GlobalPosition)) return true;
        return false;
    }
}
