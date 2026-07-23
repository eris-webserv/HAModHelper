using System.Security.Cryptography;
using BepInEx.Unity.IL2CPP;
using HAModHelper.GamePlugin.Core.Events;
using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Events;
using UnityEngine.UI;

namespace HAModHelper.GamePlugin.Networking.Systems;

/// <summary>
/// HAMP ↔ HAModHelper custom packet layer (docs/protocol/HAMP_MOD_PROTOCOL.md
/// in the HAMP repo). Speaks the game's own Packet format on the game server
/// connection: 0xE0 MOD_HELLO/MOD_WELCOME handshake plus 0xE1 MOD_CHANNEL
/// named-channel messages. Vanilla servers ignore both opcodes, so this layer
/// goes silent unless a MOD_WELCOME comes back.
/// </summary>
public sealed class NetworkManager
{
    public const byte OpModHello = 0xE0;
    public const byte OpModChannel = 0xE1;
    public const byte OpJoinConfirmed = 0x02;
    public const byte OpFriendLoginSuccess = 0x0B;
    public const short ProtocolVersion = 1;

    public const string CoreChannel = "hamp:core";
    public const string TeleChannel = "hamp:tele";

    public static NetworkManager Instance { get; } = new();
    private NetworkManager() { }

    /// <summary>True once the current game server has answered with MOD_WELCOME.</summary>
    public bool IsHAMPServer { get; private set; }
    public short ServerProtocol { get; private set; }
    public string ServerIdent { get; private set; } = "";
    public IReadOnlyList<string> ServerChannels => _serverChannels;

    /// <summary>True once the friend server has answered with MOD_WELCOME.</summary>
    public bool IsHampFriendServer { get; private set; }
    public string FriendServerIdent { get; private set; } = "";

    private readonly List<string> _serverChannels = new();
    private readonly Dictionary<string, Action<Packet>> _channelHandlers = new();
    private readonly Dictionary<string, string> _hashCache = new();

    /// <summary>
    /// Reason from a hamp:core kick notice, awaiting the disconnect that
    /// follows it. The game would otherwise overwrite its disconnect text with
    /// "Lost connection to Host"; the OnDisconnected patch consumes this to show
    /// the real reason on the menu instead. See GameServerOnDisconnectedPatch.
    /// </summary>
    private string? _pendingKickReason;

    /// <summary>Returns and clears the pending kick reason (null if none).</summary>
    internal string? ConsumePendingKickReason()
    {
        var r = _pendingKickReason;
        _pendingKickReason = null;
        return r;
    }

    public void Initialize()
    {
        RegisterChannel(CoreChannel, HandleCoreMessage);
        RegisterChannel(TeleChannel, HandleTeleMessage);
    }

    // ── Outbound ──────────────────────────────────────────────────────────

    private static Connection? GameConnection
    {
        get
        {
            var recv = GameServerReceiver.Instance;
            return recv == null ? null : recv.connection;
        }
    }

    /// <summary>Called on JOIN_CONFIRMED — fresh session, announce ourselves.</summary>
    internal void OnJoinedServer()
    {
        ResetSession();
        SendModHello();
    }

    internal void ResetSession()
    {
        IsHAMPServer = false;
        ServerProtocol = 0;
        ServerIdent = "";
        _serverChannels.Clear();
        _pendingKickReason = null;
    }

    internal void SendModHello()
    {
        var conn = GameConnection;
        if (conn == null)
        {
            HAMHMod.Logger.LogWarning("[HAMH-NET] No game server connection, MOD_HELLO not sent");
            return;
        }

        var mods = HAMHMod.LoadedMods;
        var pkt = new Packet();
        pkt.PutByte(OpModHello);
        pkt.PutShort(ProtocolVersion);
        pkt.PutString(HAMHMod.HelperVersion);
        pkt.PutShort((short)mods!.Count);
        foreach (var mod in mods) pkt.PutString(mod.ModID);
        // SUPER_HIGH so MOD_HELLO drains ahead of INITIAL_PLAYER_DATA: a Normal
        // server can then reject a debug build before it streams any world
        // data, so the client never leaves the connecting screen. Combined with
        // sending from the CONNECTION_ACK *prefix* (queued before vanilla
        // SendInitialPlayerData) — see GameServerOnReceivePatch.
        conn.Send(pkt, Connection.priority.SUPER_HIGH);

        HAMHMod.Logger.LogInfo($"[HAMH-NET] Sent MOD_HELLO ({mods.Count} mod(s))");
    }

    /// <summary>
    /// Sends a MOD_CHANNEL message. <paramref name="write"/> appends the
    /// channel payload to the packet. Returns false when there is no game
    /// server connection or the server is not HAMP (unknown channels are
    /// dropped server-side anyway, but there's no point queueing them).
    /// </summary>
    public bool SendChannelMessage(string channel, Action<Packet> write)
    {
        if (!IsHAMPServer) return false;
        var conn = GameConnection;
        if (conn == null) return false;

        var pkt = new Packet();
        pkt.PutByte(OpModChannel);
        pkt.PutString(channel);
        write(pkt);
        conn.Send(pkt, Connection.priority.DEFAULT);
        return true;
    }

    /// <summary>Asks for a page of admin-built teleporters (answer: AdminTelePageEvent).</summary>
    public bool RequestAdminTeleporterPage(short page)
    {
        return SendChannelMessage(TeleChannel, pkt =>
        {
            pkt.PutByte(0x01);
            pkt.PutShort(page);
        });
    }

    // ── Friend server handshake ───────────────────────────────────────────
    // Same MOD_HELLO/MOD_WELCOME exchange, but on the friend server
    // connection (its receiver is a separate Packet pipeline). HAMP friend
    // servers answer with their build ident; anything else drops the packet.

    internal void OnFriendServerLogin()
    {
        IsHampFriendServer = false;
        FriendServerIdent = "";

        var recv = FriendServerReceiver.Instance;
        var conn = recv == null ? null : recv.connection;
        if (conn == null)
        {
            HAMHMod.Logger.LogWarning("[HAMH-NET] No friend server connection, MOD_HELLO not sent");
            return;
        }

        var mods = HAMHMod.LoadedMods;
        var pkt = new Packet();
        pkt.PutByte(OpModHello);
        pkt.PutShort(ProtocolVersion);
        pkt.PutString(HAMHMod.HelperVersion);
        pkt.PutShort((short)mods!.Count);
        foreach (var mod in mods) pkt.PutString(mod.ModID);
        conn.Send(pkt, Connection.priority.DEFAULT);

        HAMHMod.Logger.LogInfo("[HAMH-NET] Sent MOD_HELLO to friend server");
    }

    internal void HandleFriendServerWelcome(Packet pkt)
    {
        var protocol = pkt.GetShort();
        FriendServerIdent = pkt.GetString();
        int channels = pkt.GetShort();
        for (int i = 0; i < channels; i++) pkt.GetString(); // none defined yet
        IsHampFriendServer = true;

        HAMHMod.Logger.LogInfo(
            $"[HAMH-NET] Friend server MOD_WELCOME: '{FriendServerIdent}' (protocol {protocol})");
        UpdateFriendsListServerLabel();
    }

    /// <summary>
    /// Appends the friend server build to the "Logged in as:" label on the
    /// friends screen. Safe to call any time — no-ops when the screen isn't
    /// built, the server isn't HAMP, or the line is already there.
    /// </summary>
    internal void UpdateFriendsListServerLabel()
    {
        if (!IsHampFriendServer || string.IsNullOrEmpty(FriendServerIdent)) return;

        var wpc = WindowPrefabsControl.Instance;
        if (wpc == null) return;
        var label = wpc.GetTextLegacy("FRIENDS-friends_list", "my username");
        if (label == null) return;

        const string marker = "<color=#cccccc> | Server: </color>";
        var current = label.text ?? "";
        if (current.Contains(marker)) return;
        label.text = $"{current}{marker}{FriendServerIdent}";
    }

    // ── Inbound ───────────────────────────────────────────────────────────

    /// <summary>
    /// Handler receives the packet positioned just past the channel name.
    /// One handler per channel; registering again replaces the previous one.
    /// </summary>
    public void RegisterChannel(string channel, Action<Packet> handler)
        => _channelHandlers[channel] = handler;

    public void UnregisterChannel(string channel)
        => _channelHandlers.Remove(channel);

    /// <summary>Called by the OnReceive patch with the opcode already consumed.</summary>
    internal void HandleCustomPacket(byte opcode, Packet pkt)
    {
        switch (opcode)
        {
            case OpModHello: // S→C meaning: MOD_WELCOME
            {
                ServerProtocol = pkt.GetShort();
                ServerIdent = pkt.GetString();
                _serverChannels.Clear();
                int channels = pkt.GetShort();
                for (int i = 0; i < channels; i++) _serverChannels.Add(pkt.GetString());
                IsHAMPServer = true;

                HAMHMod.Logger.LogInfo(
                    $"[HAMH-NET] MOD_WELCOME from '{ServerIdent}' (protocol {ServerProtocol}, " +
                    $"channels: {string.Join(", ", _serverChannels)})");
                EventBus.Instance.Fire(new HampServerDetectedEvent(
                    ServerProtocol, ServerIdent, _serverChannels.AsReadOnly()));
                break;
            }

            case OpModChannel:
            {
                var channel = pkt.GetString();
                if (_channelHandlers.TryGetValue(channel, out var handler))
                {
                    try
                    {
                        handler(pkt);
                    }
                    catch (Exception e)
                    {
                        HAMHMod.Logger.LogError($"[HAMH-NET] Handler for '{channel}' threw: {e}");
                    }
                }
                else
                {
                    EventBus.Instance.Fire(new UnhandledChannelMessageEvent(channel, pkt));
                }
                break;
            }
        }
    }

    // ── Built-in channels ─────────────────────────────────────────────────

    private void HandleCoreMessage(Packet pkt)
    {
        var sub = pkt.GetByte();
        switch (sub)
        {
            // Kick notice — the server drops us right after sending this.
            // Stash the reason rather than popping it up now: the disconnect
            // triggers a scene change to the menu that would dismiss any popup
            // shown here. GameServerOnDisconnectedPatch hands the reason to the
            // game's own menu disconnect popup via disconnected_string.
            case 0x01:
            {
                var reason = pkt.GetString();
                HAMHMod.Logger.LogWarning($"[HAMH-NET] Kicked by server: {reason}");
                _pendingKickReason = reason;
                EventBus.Instance.Fire(new ServerKickedEvent(reason));
                break;
            }
            default:
                HAMHMod.Logger.LogWarning($"[HAMH-NET] Unknown hamp:core sub-command 0x{sub:X2}");
                break;
        }
    }

    private void HandleTeleMessage(Packet pkt)
    {
        var sub = pkt.GetByte();
        if (sub != 0x01)
        {
            HAMHMod.Logger.LogWarning($"[HAMH-NET] Unknown hamp:tele sub-command 0x{sub:X2}");
            return;
        }

        var page = pkt.GetShort();
        var hasMore = pkt.GetByte() != 0;
        int count = pkt.GetByte();
        var entries = new List<AdminTeleporterEntry>(count);
        for (int i = 0; i < count; i++)
        {
            entries.Add(new AdminTeleporterEntry
            {
                Title = pkt.GetString(),
                Description = pkt.GetString(),
                TeleStr = pkt.GetString(),
                ToZone = pkt.GetString(),
                ToChunkX = pkt.GetShort(),
                ToChunkZ = pkt.GetShort(),
                ToInnerX = pkt.GetShort(),
                ToInnerZ = pkt.GetShort(),
                BuiltBy = pkt.GetString(),
            });
        }

        EventBus.Instance.Fire(new AdminTelePageEvent(page, hasMore, entries));
    }
}
