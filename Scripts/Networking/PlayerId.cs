using Godot;

namespace CoopWalk.Networking;

/// <summary>
/// Who a player is in the whole session: the machine (network peer) and the seat at it. Seat 0 is the
/// player who started or joined the game there, seats 1 to 3 are friends sharing the screen.
/// Packed in one number, so it travels and compares like a peer id; seat 0's id is the peer id itself.
/// 0 is nobody (a bot).
/// </summary>
public static class PlayerId
{
    public const long Invalid = -1;

    private const int SeatShift = 32; // peer ids fit in 31 bits

    public static long Of(long peer, int seat) => peer | (long)seat << SeatShift;
    public static long PeerOf(long player) => player & 0xFFFFFFFF;
    public static int SeatOf(long player) => (int)(player >> SeatShift);

    /// <summary>
    /// Inside an RPC: the player at that seat of the machine that sent it. The seat comes from the
    /// network, so a made-up one gives an id that controls nothing.
    /// </summary>
    public static long OfSender(Node receiver, int seat) =>
        seat is >= 0 and < Game.MaxPlayers ? Of(receiver.Multiplayer.GetRemoteSenderId(), seat) : Invalid;

    /// <summary>For the log: "1", or "1 (seat 2)" for a friend at the same screen.</summary>
    public static string Describe(long player) =>
        SeatOf(player) == 0 ? $"{player}" : $"{PeerOf(player)} (seat {SeatOf(player) + 1})";
}
