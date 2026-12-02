using Godot;
using Steamworks;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace CoopWalk.Networking.Steam;

/// <summary>
/// Godot multiplayer transport over Steam (ISteamNetworkingMessages): peer-to-peer through Valve's
/// relay network, so nobody needs to open ports. Star topology like ENet: clients talk only to the
/// host (peer 1), and Godot's server relay forwards client-to-client RPCs.
///
/// Every packet starts with a 3-byte header: kind, Godot channel, Godot transfer mode.
/// Handshake: the client sends Hello (with its peer id, derived from its SteamID) until the host
/// answers Welcome; then both sides report the connection to Godot.
/// </summary>
public partial class SteamPeer : MultiplayerPeerExtension
{
    private const int SteamChannel = 0;
    private const int HeaderSize = 3;
    private const int MaxReceivePerPoll = 64;
    private const double HelloInterval = 1.0;
    private const double ConnectTimeout = 20.0;

    private enum Kind : byte { Data = 0, Hello = 1, Welcome = 2, Bye = 3 }

    private record struct Packet(byte[] Data, int Peer, int Channel, TransferModeEnum Mode);

    private bool _server;
    private int _uniqueId;
    private CSteamID _host;
    private ConnectionStatus _status = ConnectionStatus.Disconnected;
    private readonly Dictionary<int, CSteamID> _peerToSteam = new();
    private readonly Dictionary<ulong, int> _steamToPeer = new();
    private readonly Queue<Packet> _incoming = new();
    private readonly IntPtr[] _receiveBuffer = new IntPtr[MaxReceivePerPoll];

    private int _targetPeer;
    private int _transferChannel;
    private TransferModeEnum _transferMode = TransferModeEnum.Reliable;
    private bool _refuseNew;
    private double _helloTimer;
    private double _connectTime;
    private ulong _lastPollMsec;

    /// <summary>Peer id for a SteamID: stable, positive, never 0 or 1 (1 is the host).</summary>
    public static int PeerIdFor(CSteamID id) => (int)(id.m_SteamID % 2147483640UL) + 2;

    public void CreateServer()
    {
        _server = true;
        _uniqueId = 1;
        _status = ConnectionStatus.Connected;
    }

    public void CreateClient(CSteamID host)
    {
        _server = false;
        _host = host;
        _uniqueId = PeerIdFor(SteamService.MyId);
        _status = ConnectionStatus.Connecting;
        _lastPollMsec = Time.GetTicksMsec();
        SendHello();
    }

    /// <summary>Called when a Steam lobby member leaves: the host drops them; a client loses the host.</summary>
    public void OnSteamUserLeft(CSteamID user)
    {
        if (_server)
        {
            if (_steamToPeer.TryGetValue(user.m_SteamID, out int peer)) RemovePeer(peer);
        }
        else if (user == _host)
        {
            LoseHost();
        }
    }

    // ---------------------------------------------------------------- MultiplayerPeerExtension

    public override int _GetAvailablePacketCount() => _incoming.Count;
    public override int _GetMaxPacketSize() => Constants.k_cbMaxSteamNetworkingSocketsMessageSizeSend - HeaderSize;
    public override int _GetPacketChannel() => _incoming.Count > 0 ? _incoming.Peek().Channel : 0;
    public override TransferModeEnum _GetPacketMode() => _incoming.Count > 0 ? _incoming.Peek().Mode : TransferModeEnum.Reliable;
    public override int _GetPacketPeer() => _incoming.Count > 0 ? _incoming.Peek().Peer : 0;
    public override byte[] _GetPacketScript() => _incoming.Count > 0 ? _incoming.Dequeue().Data : Array.Empty<byte>();

    public override void _SetTransferChannel(int channel) => _transferChannel = channel;
    public override int _GetTransferChannel() => _transferChannel;
    public override void _SetTransferMode(TransferModeEnum mode) => _transferMode = mode;
    public override TransferModeEnum _GetTransferMode() => _transferMode;
    public override void _SetTargetPeer(int peer) => _targetPeer = peer;

    public override bool _IsServer() => _server;
    public override bool _IsServerRelaySupported() => true;
    public override int _GetUniqueId() => _uniqueId;
    public override ConnectionStatus _GetConnectionStatus() => _status;
    public override void _SetRefuseNewConnections(bool enable) => _refuseNew = enable;
    public override bool _IsRefusingNewConnections() => _refuseNew;

    public override Error _PutPacketScript(byte[] buffer)
    {
        if (_status != ConnectionStatus.Connected) return Error.Unavailable;
        var packet = Wrap(Kind.Data, buffer, _transferChannel, _transferMode);
        int flags = SendFlags(_transferMode);

        if (!_server)
        {
            // Clients only talk to the host; Godot relays the rest
            return Send(_host, packet, flags) ? Error.Ok : Error.ConnectionError;
        }

        if (_targetPeer > 0)
        {
            return _peerToSteam.TryGetValue(_targetPeer, out var id) && Send(id, packet, flags) ? Error.Ok : Error.ConnectionError;
        }
        foreach (var (peer, id) in _peerToSteam)
        {
            // 0 = everyone; negative = everyone except that peer
            if (_targetPeer < 0 && peer == -_targetPeer) continue;
            Send(id, packet, flags);
        }
        return Error.Ok;
    }

    public override void _Poll()
    {
        if (_status == ConnectionStatus.Disconnected) return;

        ulong now = Time.GetTicksMsec();
        double dt = (now - _lastPollMsec) / 1000.0;
        _lastPollMsec = now;

        if (_status == ConnectionStatus.Connecting)
        {
            _connectTime += dt;
            _helloTimer += dt;
            if (_helloTimer >= HelloInterval) SendHello();
            if (_connectTime > ConnectTimeout)
            {
                GD.Print("Steam: the host did not answer");
                _status = ConnectionStatus.Disconnected;
                return;
            }
        }

        int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(SteamChannel, _receiveBuffer, MaxReceivePerPoll);
        for (int i = 0; i < count; i++)
        {
            var ptr = _receiveBuffer[i];
            var message = Marshal.PtrToStructure<SteamNetworkingMessage_t>(ptr);
            var data = new byte[message.m_cbSize];
            Marshal.Copy(message.m_pData, data, 0, message.m_cbSize);
            var sender = message.m_identityPeer.GetSteamID();
            SteamNetworkingMessage_t.Release(ptr);
            Handle(sender, data);
        }
    }

    public override void _DisconnectPeer(int peer, bool force)
    {
        if (!_server || !_peerToSteam.TryGetValue(peer, out var id)) return;
        Send(id, Wrap(Kind.Bye, Array.Empty<byte>(), 0, TransferModeEnum.Reliable), SendFlags(TransferModeEnum.Reliable));
        RemovePeer(peer);
    }

    public override void _Close()
    {
        var bye = Wrap(Kind.Bye, Array.Empty<byte>(), 0, TransferModeEnum.Reliable);
        if (_server)
        {
            foreach (var id in _peerToSteam.Values) Send(id, bye, SendFlags(TransferModeEnum.Reliable));
        }
        else if (_host.IsValid())
        {
            Send(_host, bye, SendFlags(TransferModeEnum.Reliable));
        }
        foreach (var id in _peerToSteam.Values) CloseSession(id);
        _peerToSteam.Clear();
        _steamToPeer.Clear();
        _incoming.Clear();
        _status = ConnectionStatus.Disconnected;
    }

    // ---------------------------------------------------------------- protocol

    private void Handle(CSteamID sender, byte[] data)
    {
        if (data.Length < HeaderSize) return;
        var kind = (Kind)data[0];

        if (_server)
        {
            switch (kind)
            {
                case Kind.Hello when data.Length >= HeaderSize + 4:
                    int id = BitConverter.ToInt32(data, HeaderSize);
                    bool isNew = !_steamToPeer.ContainsKey(sender.m_SteamID);
                    if (isNew)
                    {
                        if (_refuseNew || id <= 1 || _peerToSteam.ContainsKey(id)) return;
                        _peerToSteam[id] = sender;
                        _steamToPeer[sender.m_SteamID] = id;
                        GD.Print($"Steam: {SteamService.FriendName(sender)} connected as peer {id}");
                    }
                    // Welcome must go out before PeerConnected: on that signal Godot tells the new client
                    // about the other clients, and a client drops all data until it has been welcomed
                    Send(sender, Wrap(Kind.Welcome, Array.Empty<byte>(), 0, TransferModeEnum.Reliable), SendFlags(TransferModeEnum.Reliable));
                    if (isNew) EmitSignal(MultiplayerPeer.SignalName.PeerConnected, id);
                    break;
                case Kind.Data when _steamToPeer.TryGetValue(sender.m_SteamID, out int from):
                    Enqueue(data, from);
                    break;
                case Kind.Bye when _steamToPeer.TryGetValue(sender.m_SteamID, out int leaving):
                    RemovePeer(leaving);
                    break;
            }
            return;
        }

        if (sender != _host) return;
        switch (kind)
        {
            case Kind.Welcome when _status == ConnectionStatus.Connecting:
                _status = ConnectionStatus.Connected;
                _peerToSteam[1] = _host;
                _steamToPeer[_host.m_SteamID] = 1;
                GD.Print($"Steam: connected to {SteamService.FriendName(_host)}");
                EmitSignal(MultiplayerPeer.SignalName.PeerConnected, 1);
                break;
            case Kind.Data when _status == ConnectionStatus.Connected:
                Enqueue(data, 1);
                break;
            case Kind.Bye:
                LoseHost();
                break;
        }
    }

    private void Enqueue(byte[] data, int fromPeer)
    {
        var payload = new byte[data.Length - HeaderSize];
        Buffer.BlockCopy(data, HeaderSize, payload, 0, payload.Length);
        _incoming.Enqueue(new Packet(payload, fromPeer, data[1], (TransferModeEnum)data[2]));
    }

    private void SendHello()
    {
        _helloTimer = 0;
        Send(_host, Wrap(Kind.Hello, BitConverter.GetBytes(_uniqueId), 0, TransferModeEnum.Reliable),
             SendFlags(TransferModeEnum.Reliable));
    }

    private void RemovePeer(int peer)
    {
        if (!_peerToSteam.Remove(peer, out var id)) return;
        _steamToPeer.Remove(id.m_SteamID);
        CloseSession(id);
        GD.Print($"Steam: peer {peer} left");
        EmitSignal(MultiplayerPeer.SignalName.PeerDisconnected, peer);
    }

    private void LoseHost()
    {
        if (_status == ConnectionStatus.Disconnected) return;
        bool wasConnected = _status == ConnectionStatus.Connected;
        _status = ConnectionStatus.Disconnected;
        CloseSession(_host);
        _peerToSteam.Clear();
        _steamToPeer.Clear();
        GD.Print("Steam: lost the host");
        if (wasConnected) EmitSignal(MultiplayerPeer.SignalName.PeerDisconnected, 1);
    }

    private static byte[] Wrap(Kind kind, byte[] payload, int channel, TransferModeEnum mode)
    {
        var packet = new byte[payload.Length + HeaderSize];
        packet[0] = (byte)kind;
        packet[1] = (byte)channel;
        packet[2] = (byte)mode;
        Buffer.BlockCopy(payload, 0, packet, HeaderSize, payload.Length);
        return packet;
    }

    private static int SendFlags(TransferModeEnum mode)
    {
        int flags = Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
        return mode == TransferModeEnum.Reliable
            ? flags | Constants.k_nSteamNetworkingSend_Reliable
            : flags | Constants.k_nSteamNetworkingSend_Unreliable | Constants.k_nSteamNetworkingSend_NoNagle;
    }

    private static bool Send(CSteamID to, byte[] packet, int flags)
    {
        var identity = new SteamNetworkingIdentity();
        identity.SetSteamID(to);
        var handle = GCHandle.Alloc(packet, GCHandleType.Pinned);
        try
        {
            var result = SteamNetworkingMessages.SendMessageToUser(
                ref identity, handle.AddrOfPinnedObject(), (uint)packet.Length, flags, SteamChannel);
            return result == EResult.k_EResultOK;
        }
        finally
        {
            handle.Free();
        }
    }

    private static void CloseSession(CSteamID user)
    {
        var identity = new SteamNetworkingIdentity();
        identity.SetSteamID(user);
        SteamNetworkingMessages.CloseSessionWithUser(ref identity);
    }
}
