using Godot;
using Steamworks;
using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace CoopWalk.Networking.Steam;

/// <summary>
/// Thin layer over Steamworks.NET: initialization, lobbies and invites.
/// Initialized once per process (it survives scene reloads); Main pumps <see cref="RunCallbacks"/>
/// every frame and subscribes to the events. Development uses Valve's public test app 480 (Spacewar).
/// </summary>
public static class SteamService
{
    public const uint DevAppId = 480;
    public const int MaxLobbyMembers = 4;
    private const string LevelKey = "coopwalk_level";

    public static bool IsReady { get; private set; }
    public static string InitError { get; private set; } = "";
    public static CSteamID MyId { get; private set; }
    public static string MyName { get; private set; } = "";
    public static CSteamID Lobby { get; private set; } = CSteamID.Nil;
    public static bool InLobby => Lobby != CSteamID.Nil;

    /// <summary>Our lobby was created (we are the host).</summary>
    public static event Action<CSteamID> LobbyCreated;
    /// <summary>We entered a lobby; args: lobby, owner (the host). Not raised for lobbies we created.</summary>
    public static event Action<CSteamID, CSteamID> LobbyJoined;
    /// <summary>A friend's invite was accepted from the Steam overlay or friends list.</summary>
    public static event Action<CSteamID> JoinRequested;
    /// <summary>A lobby member left or disconnected, or the peer-to-peer session with them failed.</summary>
    public static event Action<CSteamID> MemberLeft;
    public static event Action<string> Failed;

    private static bool _tried;
    private static bool _creatingLobby;
    private static CallResult<LobbyCreated_t> _lobbyCreated;
    private static Callback<LobbyEnter_t> _lobbyEnter;
    private static Callback<GameLobbyJoinRequested_t> _joinRequested;
    private static Callback<LobbyChatUpdate_t> _chatUpdate;
    private static Callback<SteamNetworkingMessagesSessionRequest_t> _sessionRequest;
    private static Callback<SteamNetworkingMessagesSessionFailed_t> _sessionFailed;

    /// <summary>Starts Steam once. Safe to call again; returns whether Steam is usable.</summary>
    public static bool Init()
    {
        if (_tried) return IsReady;
        _tried = true;

        try
        {
            NativeLibrary.SetDllImportResolver(typeof(SteamAPI).Assembly, ResolveSteamApi);
            // Without a Steam launch, the app id comes from the environment (instead of steam_appid.txt)
            System.Environment.SetEnvironmentVariable("SteamAppId", DevAppId.ToString());
            System.Environment.SetEnvironmentVariable("SteamGameId", DevAppId.ToString());

            var result = SteamAPI.InitEx(out var message);
            if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
            {
                InitError = result == ESteamAPIInitResult.k_ESteamAPIInitResult_NoSteamClient
                    ? Core.Loc.T("Steam is not running: open the Steam client to play online. LAN / IP play still works.")
                    : $"Steam unavailable ({result}): {message.Trim()}";
                GD.Print(InitError);
                return false;
            }
        }
        catch (Exception e)
        {
            InitError = $"Steam unavailable: {e.Message}";
            GD.Print(InitError);
            return false;
        }

        IsReady = true;
        MyId = SteamUser.GetSteamID();
        MyName = SteamFriends.GetPersonaName();
        SteamNetworkingUtils.InitRelayNetworkAccess();

        _lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
        _lobbyEnter = Callback<LobbyEnter_t>.Create(OnLobbyEnter);
        _joinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => JoinRequested?.Invoke(r.m_steamIDLobby));
        _chatUpdate = Callback<LobbyChatUpdate_t>.Create(OnChatUpdate);
        _sessionRequest = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
        // A dropped network: the lobby may not notice (or be able to tell us), the session does
        _sessionFailed = Callback<SteamNetworkingMessagesSessionFailed_t>.Create(
            r => MemberLeft?.Invoke(r.m_info.m_identityRemote.GetSteamID()));

        GD.Print($"Steam ready: {MyName} ({MyId})");
        return true;
    }

    /// <summary>Loads steam_api64.dll from the project folder (editor) or next to the executable (export).</summary>
    private static IntPtr ResolveSteamApi(string name, Assembly assembly, DllImportSearchPath? path)
    {
        if (!name.Contains("steam_api")) return IntPtr.Zero;
        string file = OS.GetName() == "Windows" ? "steam_api64.dll" : "libsteam_api.so";
        foreach (var dir in new[] { ProjectSettings.GlobalizePath("res://"), System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) })
        {
            var full = System.IO.Path.Combine(dir ?? "", file);
            if (System.IO.File.Exists(full) && NativeLibrary.TryLoad(full, out var handle)) return handle;
        }
        return IntPtr.Zero;
    }

    public static void RunCallbacks()
    {
        if (IsReady) SteamAPI.RunCallbacks();
    }

    // ---------------------------------------------------------------- lobbies

    public static void CreateLobby(string levelId)
    {
        if (!IsReady || _creatingLobby) return;
        _creatingLobby = true;
        _pendingLevel = levelId;
        _lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, MaxLobbyMembers));
    }

    private static string _pendingLevel = "";

    private static void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
    {
        _creatingLobby = false;
        if (ioFailure || result.m_eResult != EResult.k_EResultOK)
        {
            Failed?.Invoke(Loc.T("Could not create a Steam lobby ({0})", result.m_eResult));
            return;
        }
        Lobby = new CSteamID(result.m_ulSteamIDLobby);
        SteamMatchmaking.SetLobbyData(Lobby, LevelKey, _pendingLevel);
        SteamMatchmaking.SetLobbyData(Lobby, "name", $"{MyName}'s forest");
        // Friends see "Join Game" in their friends list
        SteamFriends.SetRichPresence("connect", $"+connect_lobby {Lobby.m_SteamID}");
        GD.Print($"Steam lobby created: {Lobby.m_SteamID}");
        LobbyCreated?.Invoke(Lobby);
    }

    public static void JoinLobby(CSteamID lobby)
    {
        if (!IsReady) return;
        SteamMatchmaking.JoinLobby(lobby);
    }

    private static void OnLobbyEnter(LobbyEnter_t result)
    {
        var lobby = new CSteamID(result.m_ulSteamIDLobby);
        if (result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
        {
            var response = (EChatRoomEnterResponse)result.m_EChatRoomEnterResponse;
            string reason = response switch
            {
                EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist => "it no longer exists",
                EChatRoomEnterResponse.k_EChatRoomEnterResponseFull => "it is full",
                _ => response.ToString(),
            };
            Failed?.Invoke(Loc.T("Could not join the Steam lobby: {0}.", reason));
            return;
        }
        Lobby = lobby;
        var owner = SteamMatchmaking.GetLobbyOwner(lobby);
        if (owner == MyId) return; // our own lobby: LobbyCreated already handled it
        GD.Print($"Joined Steam lobby {lobby.m_SteamID}, host {SteamFriends.GetFriendPersonaName(owner)}");
        LobbyJoined?.Invoke(lobby, owner);
    }

    private static void OnChatUpdate(LobbyChatUpdate_t update)
    {
        const uint leftMask = (uint)(EChatMemberStateChange.k_EChatMemberStateChangeLeft |
                                     EChatMemberStateChange.k_EChatMemberStateChangeDisconnected |
                                     EChatMemberStateChange.k_EChatMemberStateChangeKicked |
                                     EChatMemberStateChange.k_EChatMemberStateChangeBanned);
        if ((update.m_rgfChatMemberStateChange & leftMask) != 0)
            MemberLeft?.Invoke(new CSteamID(update.m_ulSteamIDUserChanged));
    }

    public static void LeaveLobby()
    {
        if (!IsReady || !InLobby) return;
        SteamMatchmaking.LeaveLobby(Lobby);
        SteamFriends.ClearRichPresence();
        Lobby = CSteamID.Nil;
    }

    /// <summary>
    /// Invites friends to our lobby. Returns a message for the player.
    /// The Steam overlay only attaches when Steam launched the game; started from a plain .exe it never
    /// opens (the old F2 did nothing). Then we invite the friends who are in this game right now
    /// directly; others can use "Join Game" in the friends list or the lobby ID.
    /// </summary>
    public static string InviteFriends()
    {
        if (!IsReady) return "Steam is not available.";
        if (!InLobby) return "Host on Steam first, then invite friends.";
        if (SteamUtils.IsOverlayEnabled())
        {
            SteamFriends.ActivateGameOverlayInviteDialog(Lobby);
            return "";
        }

        int invited = 0;
        int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
        for (int i = 0; i < count; i++)
        {
            var friend = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
            if (!SteamFriends.GetFriendGamePlayed(friend, out var game) || game.m_gameID.AppID().m_AppId != DevAppId) continue;
            if (SteamMatchmaking.InviteUserToLobby(Lobby, friend)) invited++;
        }
        return invited > 0
            ? Loc.T("Invited {0} friend(s) who are in the game. Others: Join Game in the Steam friends list, or send them the lobby ID.", invited)
            : "No friends are in the game right now. Use Join Game in the Steam friends list, or send them the lobby ID.";
    }

    public static string FriendName(CSteamID id) => IsReady ? SteamFriends.GetFriendPersonaName(id) : id.ToString();

    /// <summary>Lobby id from "+connect_lobby <id>" (set by Steam when launched from an invite).</summary>
    public static CSteamID LobbyFromCommandLine()
    {
        var args = OS.GetCmdlineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var id)) return new CSteamID(id);
        }
        return CSteamID.Nil;
    }

    /// <summary>Accept peer-to-peer sessions only from members of our current lobby.</summary>
    private static void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t request)
    {
        var remote = request.m_identityRemote;
        var user = remote.GetSteamID();
        if (!InLobby) return;
        int count = SteamMatchmaking.GetNumLobbyMembers(Lobby);
        for (int i = 0; i < count; i++)
        {
            if (SteamMatchmaking.GetLobbyMemberByIndex(Lobby, i) == user)
            {
                SteamNetworkingMessages.AcceptSessionWithUser(ref remote);
                return;
            }
        }
        GD.Print($"Rejected a Steam session from {user}: not in our lobby");
    }
}
