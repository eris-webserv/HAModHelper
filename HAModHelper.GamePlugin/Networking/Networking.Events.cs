using HAModHelper.GamePlugin.Base.Events;

namespace HAModHelper.GamePlugin.Networking.Events;

/// <summary>
/// Fired when the server answers our MOD_HELLO with MOD_WELCOME — we are on a
/// HAMP server with mod support. Vanilla-faithful servers never send this.
/// </summary>
public class HampServerDetectedEvent : BaseEvent
{
    public short ProtocolVersion { get; }
    public string ServerIdent { get; }
    public IReadOnlyList<string> Channels { get; }

    public HampServerDetectedEvent(short protocolVersion, string serverIdent, IReadOnlyList<string> channels)
    {
        ProtocolVersion = protocolVersion;
        ServerIdent = serverIdent;
        Channels = channels;
    }
}

/// <summary>
/// Fired when the server sends a hamp:core kick notice. The connection is
/// about to be dropped server-side; this exists so UI can show a real reason
/// instead of a generic connection loss.
/// </summary>
public class ServerKickedEvent : BaseEvent
{
    public string Reason { get; }

    public ServerKickedEvent(string reason)
    {
        Reason = reason;
    }
}

/// <summary>
/// Fired for a MOD_CHANNEL message whose channel has no registered handler.
/// The packet's read position is just past the channel name.
/// </summary>
public class UnhandledChannelMessageEvent : BaseEvent
{
    public string Channel { get; }
    public Packet Packet { get; }

    public UnhandledChannelMessageEvent(string channel, Packet packet)
    {
        Channel = channel;
        Packet = packet;
    }
}

/// <summary>One teleporter entry from the hamp:tele admin page response.</summary>
public class AdminTeleporterEntry
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    /// <summary>"zone,cx,cz,tx,tz" — key for the screenshot cache (S→C 0x32).</summary>
    public required string TeleStr { get; init; }
    public required string ToZone { get; init; }
    public short ToChunkX { get; init; }
    public short ToChunkZ { get; init; }
    public short ToInnerX { get; init; }
    public short ToInnerZ { get; init; }
    public required string BuiltBy { get; init; }
}

/// <summary>
/// Fired when the server answers a RequestAdminTeleporterPage call
/// (hamp:tele sub 0x01). Entries are admin-built teleporters only.
/// </summary>
public class AdminTelePageEvent : BaseEvent
{
    public short Page { get; }
    public bool HasMore { get; }
    public IReadOnlyList<AdminTeleporterEntry> Entries { get; }

    public AdminTelePageEvent(short page, bool hasMore, IReadOnlyList<AdminTeleporterEntry> entries)
    {
        Page = page;
        HasMore = hasMore;
        Entries = entries;
    }
}
