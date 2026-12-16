using Godot;

namespace CoopWalk.Fairies;

/// <summary>
/// Replicates a fairy's state from the peer that drives her. Not a MultiplayerSynchronizer because
/// fairies change owner at runtime: packets from the old owner are still in flight after a swap or a
/// disconnect (and the new owner's can arrive before the swap does). Every packet carries the ownership
/// epoch, so those are dropped instead of being applied or logged as errors.
/// </summary>
public partial class FairySync : Node
{
    /// <summary>How many times the fairy has changed hands. Equal on every peer.</summary>
    public int Epoch { get; private set; }

    private FairyCharacter _fairy;
    private uint _sent;
    private uint _received;

    public override void _Ready() => _fairy = GetParent<FairyCharacter>();

    public void SetEpoch(int epoch)
    {
        Epoch = epoch;
        _received = 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        // Peer first: asking who has authority is an error while no peer is assigned
        var peer = Multiplayer.MultiplayerPeer;
        if (peer == null || peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected) return;
        if (!IsMultiplayerAuthority()) return;
        if (Multiplayer.GetPeers().Length == 0) return;
        Rpc(nameof(Receive), Epoch, ++_sent, _fairy.Position, _fairy.Rotation, _fairy.MagicActive, _fairy.MagicAim,
            _fairy.Energy, _fairy.Clinging, _fairy.Hanging, _fairy.Launched, _fairy.Riding, _fairy.Reeling, (int)_fairy.Emote.Mood);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void Receive(int epoch, uint sequence, Vector3 position, Vector3 rotation, bool magicActive, Vector3 magicAim,
        float energy, bool clinging, bool hanging, bool launched, int riding, bool reeling, int mood)
    {
        if (epoch != Epoch || Multiplayer.GetRemoteSenderId() != GetMultiplayerAuthority()) return;
        if (sequence <= _received) return; // unreliable packets can arrive out of order
        _received = sequence;
        _fairy.Position = position;
        _fairy.Rotation = rotation;
        _fairy.MagicActive = magicActive;
        _fairy.MagicAim = magicAim;
        _fairy.Energy = energy;
        _fairy.Clinging = clinging;
        _fairy.Hanging = hanging;
        _fairy.Launched = launched;
        _fairy.Riding = riding;
        _fairy.Reeling = reeling;
        _fairy.Emote.Mood = (BotMood)mood;
    }
}
