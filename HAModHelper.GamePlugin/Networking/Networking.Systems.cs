using System.Security.Cryptography;
using BepInEx.Unity.IL2CPP;
using HAModHelper.GamePlugin.Core.Events;
using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Events;
using HAModHelper.GamePlugin.PublicServer.Systems;
using UnityEngine.UI;

namespace HAModHelper.GamePlugin.Networking.Systems;

/// <summary>
/// HAMP ↔ HAModHelper custom packet layer (docs/protocol/HAMP_MOD_PROTOCOL.md
/// in the HAMP repo). Speaks the game's own Packet format on the game server
/// connection: 0xE0 MOD_HELLO/MOD_WELCOME handshake plus 0xE1 MOD_CHANNEL
/// named-channel messages. Vanilla servers ignore both opcodes, so this layer
/// goes silent unless a MOD_WELCOME comes back.
/// </summary>
public sealed partial class NetworkManager
{
    public const byte OpModHello = 0xE0;
    public const byte OpModChannel = 0xE1;
    public const byte OpJoinConfirmed = 0x02;
    public const byte OpFriendLoginSuccess = 0x0B;
    public const short ProtocolVersion = 2;

    public const string CoreChannel = "hamp:core";
    public const string TeleChannel = "hamp:tele";
    public const string StaffChannel = "hamp:staff";

    public static NetworkManager Instance { get; } = new();
    private NetworkManager() { }

    /// <summary>True once the current game server has answered with MOD_WELCOME.</summary>
    public bool IsHAMPServer { get; private set; }
    public bool IsRelay { get; private set; }
    public string? ChannelSender { get; private set; }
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
        RegisterChannel(StaffChannel, HandleStaff);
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
        PublicServerLayout.Reset();
        ResetStaff();
        IsHAMPServer = false;
        IsRelay = false;
        ChannelSender = null;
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

        conn.Send(BuildHello(), Connection.priority.SUPER_HIGH);
    }

    private static Packet BuildHello()
    {
        var mods = HAMHMod.LoadedMods;
        var pkt = new Packet();
        pkt.PutByte(OpModHello);
        pkt.PutShort(ProtocolVersion);
        pkt.PutString(HAMHMod.HelperVersion);
        pkt.PutShort((short)mods.Count);
        foreach (var mod in mods)
        {
            pkt.PutString(mod.ModID);
            pkt.PutByte((byte)(mod.Side == ModSide.Both ? 1 : 0));
        }
        return pkt;
    }

    public bool SendChannelMessage(string channel, Action<Packet> write)
        => SendChannelMessage(channel, write, null);

    /// <summary>Relay broadcasts by default. An empty recipient list targets nobody. Full always sends to the server.</summary>
    public bool SendChannelMessage(string channel, Action<Packet> write, IReadOnlyList<string>? recipients)
    {
        if (!IsHAMPServer || GameConnection is not { } conn) return false;
        if (IsRelay && (channel.StartsWith("hamp:", StringComparison.OrdinalIgnoreCase)
            || recipients?.Count is 0 or > 128)) return false;

        var pkt = new Packet();
        pkt.PutByte(OpModChannel);
        pkt.PutString(channel);
        if (IsRelay)
        {
            pkt.PutShort((short)(recipients?.Count ?? -1));
            if (recipients != null)
                foreach (var name in recipients) pkt.PutString(name.ToLowerInvariant());
        }
        write(pkt);
        conn.Send(pkt, Connection.priority.DEFAULT);
        return true;
    }

    /// <summary>Request a page of marked portals (answer: AdminTelePageEvent).</summary>
    public bool RequestAdminTeleporterPage(short page)
    {
        if (page < 0 || !PublicServerLayout.Enabled || !_serverChannels.Contains(TeleChannel)) return false;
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
        ResetFriends();

        var recv = FriendServerReceiver.Instance;
        var conn = recv == null ? null : recv.connection;
        if (conn == null)
        {
            HAMHMod.Logger.LogWarning("[HAMH-NET] No friend server connection, MOD_HELLO not sent");
            return;
        }

        conn.Send(BuildHello(), Connection.priority.DEFAULT);

        HAMHMod.Logger.LogInfo("[HAMH-NET] Sent MOD_HELLO to friend server");
    }

    internal void HandleFriendServerWelcome(Packet pkt)
    {
        var protocol = pkt.GetShort();
        FriendServerIdent = pkt.GetString();
        int channels = pkt.GetShort();
        bool moderation = false;
        for (int i = 0; i < channels; i++)
        {
            var channel = pkt.GetString();
            if (channel == "hamp:moderation") moderation = true;
            if (channel == "hamp:review") CanReview = true;
            if (channel == "hamp:accounts") CanManageAccounts = true;
        }
        IsHampFriendServer = true;
        if (moderation) SendModeration(0);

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
                IsRelay = ServerProtocol >= 2 && pkt.GetByte() == 1;
                IsHAMPServer = true;
                if (!IsRelay && ServerProtocol >= 2 && _serverChannels.Contains(TeleChannel))
                    SendChannelMessage(TeleChannel, p => p.PutByte(2));
                if (!IsRelay && ServerProtocol >= 2 && _serverChannels.Contains(StaffChannel))
                    SendChannelMessage(StaffChannel, p => p.PutByte(0));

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
                var previous = ChannelSender;
                try
                {
                    ChannelSender = IsRelay && !channel.StartsWith("hamp:", StringComparison.OrdinalIgnoreCase)
                        ? pkt.GetString() : null;
                    if (_channelHandlers.TryGetValue(channel, out var handler)) handler(pkt);
                    else EventBus.Instance.Fire(new UnhandledChannelMessageEvent(channel, pkt));
                }
                catch (Exception e)
                {
                    HAMHMod.Logger.LogError($"[HAMH-NET] Handler for '{channel}' threw: {e}");
                }
                finally { ChannelSender = previous; }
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
            case 0x02:
            {
                var reason = sub == 1 ? pkt.GetString() : InvalidMods(pkt);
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

    private static string InvalidMods(Packet pkt)
    {
        var lines = new List<string> { "Incompatible mods" };
        ReadList("Missing");
        ReadList("Extra");
        return string.Join("\n", lines);

        void ReadList(string label)
        {
            int count = pkt.GetShort();
            if (count <= 0) return;
            lines.Add($"{label} ({count}):");
            for (int i = 0; i < count; i++)
            {
                var id = pkt.GetString().Replace('<', '‹').Replace('>', '›');
                int at = id.LastIndexOf('@');
                if (at > 0 && id.Length - at > 9) id = $"{id[..at]} ({id.Substring(at + 1, 8)})";
                lines.Add($"- {id}");
            }
        }
    }

    private void HandleTeleMessage(Packet pkt)
    {
        if (!IsHAMPServer || IsRelay || ServerProtocol < 2 || !_serverChannels.Contains(TeleChannel)) return;
        var sub = pkt.GetByte();
        if (sub == 2)
        {
            bool moderator = pkt.GetByte() == 1;
            int total = pkt.GetShort();
            if (total is < 0 or > 3) return;
            var marked = new HashSet<string>();
            for (int i = 0; i < total; i++) marked.Add(pkt.GetString());
            PublicServerLayout.Status(moderator, marked);
            return;
        }
        if (sub != 0x01)
        {
            HAMHMod.Logger.LogWarning($"[HAMH-NET] Unknown hamp:tele sub-command 0x{sub:X2}");
            return;
        }

        var page = pkt.GetShort();
        var hasMore = pkt.GetByte() != 0;
        int count = pkt.GetByte();
        if (page < 0 || count > 3) return;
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

        var result = new AdminTelePageEvent(page, hasMore, entries);
        PublicServerLayout.Receive(result);
        EventBus.Instance.Fire(result);
    }
}
