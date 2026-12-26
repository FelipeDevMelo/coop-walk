using Godot;
using System;
using System.Collections.Generic;

namespace CoopWalk.Audio;

/// <summary>
/// Proximity voice chat, built on Godot audio and the game's own network:
/// the microphone is captured from a muted audio bus, resampled to 16 kHz mono, compressed with
/// mu-law (8 bits per sample, 128 kbps per speaker), and sent in 40 ms packets on an unreliable
/// channel. Each receiver plays the voice from a 3D audio source on the speaker's fairy, so the
/// volume falls off with distance in the world; someone still in the lobby has no fairy and is
/// heard flat. Transport-agnostic: works over ENet or Steam.
/// The player's microphone choices live in <see cref="VoiceSettings"/>.
/// </summary>
public partial class VoiceChat : Node
{
    private const int SampleRate = 16000;
    private const int PacketSamples = 640;        // 40 ms
    private const double VoiceHangover = 0.35;    // keep sending this long after speech stops
    private const float HearingDistance = 30f;    // beyond this a fairy's voice is silent
    private const int VoiceChannel = 1;
    private const string FairyVoiceBus = "FairyVoice";
    private const string MicBus = "Mic";
    private const float FairyPitch = 1.45f;       // higher, "small" fairy voices

    /// <summary>The fairy a machine's voice comes from: its first player's, or null to hear it flat. Set by Main.</summary>
    public Func<long, FairyCharacter> FairyOfPeer { get; set; } = _ => null;

    /// <summary>Whether we are in a game, controlling a fairy or choosing one. Set by Main.</summary>
    public Func<bool> CanTalk { get; set; } = () => false;
    /// <summary>A text field has the keyboard, so the voice keys are just letters.</summary>
    public System.Func<bool> IsTyping { get; set; } = () => false;

    /// <summary>Open mic: send whenever speech is detected. Otherwise push-to-talk only.</summary>
    public bool OpenMic
    {
        get => VoiceSettings.OpenMic;
        set
        {
            VoiceSettings.OpenMic = value;
            VoiceSettings.Save();
        }
    }

    /// <summary>Current microphone loudness on the settings meter's 0..1 scale.</summary>
    public float InputLevel { get; private set; }

    /// <summary>Testing: send a 440 Hz tone instead of the microphone.</summary>
    public bool TestTone { get; set; }

    public bool IsTalking { get; private set; }
    public int PacketsReceived { get; private set; }

    private AudioEffectCapture _capture;
    private double _resamplePos;
    private readonly List<float> _pending = new();
    private double _hangover;
    private double _tonePhase;
    private readonly Dictionary<FairyCharacter, AudioStreamGeneratorPlayback> _playbacks = new();
    private readonly Dictionary<long, AudioStreamGeneratorPlayback> _flat = new(); // by peer

    public override void _Ready()
    {
        // The settings meter must also move while split-screen pauses the tree
        ProcessMode = ProcessModeEnum.Always;
        VoiceSettings.Load();

        // Audio buses outlive the scene, which reloads on leaving a session: reuse them. A second
        // "Mic" bus would be renamed, leaving the microphone on the old one and us reading silence.
        EnsureBus(FairyVoiceBus, () => new AudioEffectPitchShift { PitchScale = FairyPitch });
        // A muted bus with a capture effect: we read the microphone without hearing ourselves
        int bus = EnsureBus(MicBus, () => new AudioEffectCapture { BufferLength = 0.5f });
        AudioServer.SetBusMute(bus, true);
        _capture = (AudioEffectCapture)AudioServer.GetBusEffect(bus, 0);
        _capture.ClearBuffer();

        ApplyVoiceVolume();
        var mic = new AudioStreamPlayer { Name = "Microphone", Stream = new AudioStreamMicrophone(), Bus = MicBus };
        AddChild(mic);
        if (System.Array.IndexOf(AudioServer.GetInputDeviceList(), VoiceSettings.InputDevice) >= 0)
            AudioServer.InputDevice = VoiceSettings.InputDevice;
        mic.Play();
    }

    private static int EnsureBus(string name, Func<AudioEffect> effect)
    {
        int bus = AudioServer.GetBusIndex(name);
        if (bus >= 0) return bus;
        bus = AudioServer.BusCount;
        AudioServer.AddBus();
        AudioServer.SetBusName(bus, name);
        AudioServer.AddBusEffect(bus, effect());
        return bus;
    }

    /// <summary>Applies the "friends' voices" volume setting.</summary>
    public void ApplyVoiceVolume() => AudioServer.SetBusVolumeDb(
        AudioServer.GetBusIndex(FairyVoiceBus), Mathf.LinearToDb(Mathf.Max(VoiceSettings.VoiceVolume, 0.0001f)));

    /// <summary>Switches the microphone and restarts the capture on it.</summary>
    public void SelectInputDevice(string device)
    {
        VoiceSettings.InputDevice = device;
        VoiceSettings.Save();
        var mic = GetNode<AudioStreamPlayer>("Microphone");
        mic.Stop();
        AudioServer.InputDevice = device;
        _capture.ClearBuffer();
        mic.Play();
    }

    public override void _Process(double delta)
    {
        if (CanTalk() && !IsTyping() && Input.IsActionJustPressed(InputSetup.ToggleOpenMic))
        {
            OpenMic = !OpenMic;
            GD.Print($"Open mic {(OpenMic ? "on" : "off")}");
        }

        var samples = TestTone ? MakeTone(delta) : ReadMicrophone();
        float level = samples.Length > 0 ? VoiceSettings.MeterLevel(Rms(samples)) : 0f;
        InputLevel = Mathf.Max(level, InputLevel - (float)delta * 1.5f); // quick rise, slow fall
        if (!CanTalk())
        {
            _pending.Clear();
            IsTalking = false;
            return;
        }

        _pending.AddRange(samples);
        bool pushToTalk = !IsTyping() && Input.IsActionPressed(InputSetup.PushToTalk);
        while (_pending.Count >= PacketSamples)
        {
            var frame = _pending.GetRange(0, PacketSamples).ToArray();
            _pending.RemoveRange(0, PacketSamples);

            bool speech = VoiceSettings.MeterLevel(Rms(frame)) > VoiceSettings.Threshold;
            if (TestTone || pushToTalk || (OpenMic && speech)) _hangover = VoiceHangover;
            else _hangover -= PacketSamples / (double)SampleRate;

            IsTalking = _hangover > 0;
            if (IsTalking) Rpc(nameof(ReceiveVoice), Encode(frame));
        }
    }

    /// <summary>Reads everything the microphone captured since last frame, as 16 kHz mono.</summary>
    private float[] ReadMicrophone()
    {
        int available = _capture.GetFramesAvailable();
        if (available < 2) return Array.Empty<float>();
        var buffer = _capture.GetBuffer(available);

        // Linear resampling from the mix rate (44.1 or 48 kHz) down to 16 kHz, mixing to mono
        double step = AudioServer.GetMixRate() / SampleRate;
        var output = new List<float>(available / 2);
        while (_resamplePos < buffer.Length - 1)
        {
            int i = (int)_resamplePos;
            float t = (float)(_resamplePos - i);
            float a = (buffer[i].X + buffer[i].Y) * 0.5f;
            float b = (buffer[i + 1].X + buffer[i + 1].Y) * 0.5f;
            output.Add(Mathf.Clamp((a + (b - a) * t) * VoiceSettings.MicGain, -1f, 1f));
            _resamplePos += step;
        }
        _resamplePos = Math.Max(0, _resamplePos - buffer.Length);
        return output.ToArray();
    }

    private float[] MakeTone(double delta)
    {
        int count = (int)(delta * SampleRate);
        var tone = new float[count];
        for (int i = 0; i < count; i++)
        {
            tone[i] = 0.2f * Mathf.Sin((float)_tonePhase);
            _tonePhase += Mathf.Tau * 440.0 / SampleRate;
        }
        return tone;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false,
         TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = VoiceChannel)]
    private void ReceiveVoice(byte[] packet)
    {
        long sender = Multiplayer.GetRemoteSenderId();
        var fairy = FairyOfPeer(sender);
        var playback = fairy != null ? PlaybackFor(fairy) : FlatPlayback(sender);
        var frames = Decode(packet);
        if (playback.CanPushBuffer(frames.Length)) playback.PushBuffer(frames);
        fairy?.MarkTalking();

        PacketsReceived++;
        if (PacketsReceived == 1 || PacketsReceived % 50 == 0)
            GD.Print($"Voice: {PacketsReceived} packets received (last from {fairy?.Stats.DisplayName ?? "the lobby"})");
    }

    /// <summary>A 3D voice source on the fairy: the voice comes from where she stands.</summary>
    private AudioStreamGeneratorPlayback PlaybackFor(FairyCharacter fairy)
    {
        if (_playbacks.TryGetValue(fairy, out var existing)) return existing;
        var player = new AudioStreamPlayer3D
        {
            Name = "Voice",
            Stream = new AudioStreamGenerator { MixRate = SampleRate, BufferLength = 0.5f },
            MaxDistance = HearingDistance,
            UnitSize = 8f,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
            Position = new Vector3(0, fairy.BodyHeight * 0.8f, 0),
            Bus = FairyVoiceBus,
        };
        fairy.AddChild(player);
        player.Play();
        var playback = (AudioStreamGeneratorPlayback)player.GetStreamPlayback();
        _playbacks[fairy] = playback;
        return playback;
    }

    /// <summary>The voice of a machine whose players are in the lobby, or heard from there.</summary>
    private AudioStreamGeneratorPlayback FlatPlayback(long peer)
    {
        if (_flat.TryGetValue(peer, out var existing)) return existing;
        var player = new AudioStreamPlayer
        {
            Name = $"LobbyVoice{peer}", Bus = FairyVoiceBus,
            Stream = new AudioStreamGenerator { MixRate = SampleRate, BufferLength = 0.5f },
        };
        AddChild(player);
        player.Play();
        return _flat[peer] = (AudioStreamGeneratorPlayback)player.GetStreamPlayback();
    }

    private static float Rms(float[] frame)
    {
        double sum = 0;
        foreach (var s in frame) sum += s * s;
        return (float)Math.Sqrt(sum / frame.Length);
    }

    // ---------------------------------------------------------------- mu-law (G.711)

    private static byte[] Encode(float[] samples)
    {
        var bytes = new byte[samples.Length];
        for (int i = 0; i < samples.Length; i++)
            bytes[i] = MuLawEncode((short)(Mathf.Clamp(samples[i], -1f, 1f) * 32767f));
        return bytes;
    }

    private static Vector2[] Decode(byte[] bytes)
    {
        var frames = new Vector2[bytes.Length];
        for (int i = 0; i < bytes.Length; i++)
        {
            float s = MuLawDecode(bytes[i]) / 32768f;
            frames[i] = new Vector2(s, s);
        }
        return frames;
    }

    private const int MuLawBias = 0x84;
    private const int MuLawClip = 32635;

    public static byte MuLawEncode(short pcm)
    {
        int sign = (pcm >> 8) & 0x80;
        int sample = sign != 0 ? -pcm : pcm;
        if (sample > MuLawClip) sample = MuLawClip;
        sample += MuLawBias;
        int exponent = 7;
        for (int mask = 0x4000; (sample & mask) == 0 && exponent > 0; mask >>= 1) exponent--;
        int mantissa = (sample >> (exponent + 3)) & 0x0F;
        return (byte)~(sign | (exponent << 4) | mantissa);
    }

    public static short MuLawDecode(byte mulaw)
    {
        int value = ~mulaw;
        int sign = value & 0x80;
        int exponent = (value >> 4) & 0x07;
        int mantissa = value & 0x0F;
        int sample = ((mantissa << 3) + MuLawBias) << exponent;
        sample -= MuLawBias;
        return (short)(sign != 0 ? -sample : sample);
    }
}
