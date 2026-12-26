namespace CoopWalk.Networking;

/// <summary>A game a client can connect to: a LAN / IP address, or a Steam lobby ID.</summary>
public sealed record JoinTarget(bool IsSteam, string Address)
{
    public override string ToString() => IsSteam ? "the Steam lobby" : Address;
}

/// <summary>What a client must remember across the scene reload that follows a lost connection.</summary>
public static class LostSession
{
    /// <summary>The game we were disconnected from without asking for it, or null: offered as "Rejoin".</summary>
    public static JoinTarget Target { get; set; }

    /// <summary>How many players shared this screen, so that a rejoin brings them all back.</summary>
    public static int Players { get; set; } = 1;

    /// <summary>What happened, for the menu to show once after the reload; null when there is nothing to say.</summary>
    public static string Notice { get; set; }
}
