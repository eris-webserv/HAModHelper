using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Menu.Systems;

namespace HAModHelper.GamePlugin.Networking.Systems;

/// <summary>HAMH overrides the saved Friend destination; Game connections are only observed.</summary>
public static class ServerControl
{
    public const string DefaultFriendIp = "hamp.erisws.com";
    public const int DefaultFriendPort = 7002;
    public const int DefaultGamePort = 7005;
    private const string IpType = "ipv4";

    /// <summary>Last address handed to ConnectToGameServer, "" before the first join.</summary>
    public static string GameServerIp { get; internal set; } = "";
    public static int GameServerPort { get; internal set; }

    public static Connection.connection_status GameServerStatus
    {
        get
        {
            var gsc = GameServerConnector.Instance;
            var conn = gsc == null ? null : gsc.game_server_connection;
            return conn == null ? Connection.connection_status.not_connected : conn.GetStatus();
        }
    }

    public static Connection.connection_status FriendServerStatus
    {
        get
        {
            var fsc = FriendServerConnector.Instance;
            var conn = fsc == null ? null : fsc.friend_server_connection;
            return conn == null ? Connection.connection_status.not_connected : conn.GetStatus();
        }
    }

    /// <summary>Where the friend server connection will be pointed on next build.</summary>
    public static (string Ip, int Port, bool Custom) GetFriendServer()
    {
        if (MenuSettings.Current.FriendServer is { } address &&
            FriendEndpoint.Parse(address) is { } selected)
            return (selected.Host, selected.Port, selected != FriendEndpoint.Default);
        var pd = PlayerData.Instance;
        if (pd != null && pd.GetGlobalString("connect_to") == "custom")
        {
            var ip = pd.GetGlobalString("custom_ip");
            if (FriendEndpoint.Parse($"{ip}:{pd.GetGlobalString("custom_port")}") is { } legacy
                && !(legacy.Host == "104.45.198.157" && legacy.Port is 7002 or 7003))
                return (legacy.Host, legacy.Port, legacy != FriendEndpoint.Default);
        }
        return (DefaultFriendIp, DefaultFriendPort, false);
    }

    public static bool SetFriendServer(string ip, int port)
    {
        var pd = PlayerData.Instance;
        if (pd == null) return false;

        if (FriendEndpoint.Parse($"{ip}:{port}") is not { } address) return false;
        (MenuSettings.Current with { FriendServer = address.ToString() }).Save();
        pd.SetGlobalString("custom_ip", ip);
        pd.SetGlobalString("custom_port", port.ToString());
        pd.SetGlobalString("connect_to", "custom");
        HAMHMod.Logger.LogInfo($"[HAMH-NET] Friend server set to {ip}:{port}");
        return true;
    }

    public static bool ResetFriendServer()
    {
        var pd = PlayerData.Instance;
        if (pd == null) return false;

        (MenuSettings.Current with { FriendServer = null }).Save();
        pd.SetGlobalString("connect_to", "");
        HAMHMod.Logger.LogInfo("[HAMH-NET] Friend server reset to default");
        return true;
    }

    /// <summary>Drops the friend server connection and rebuilds it from the current globals.</summary>
    public static bool ReconnectFriendServer()
    {
        var fsc = FriendServerConnector.Instance;
        if (fsc == null) return false;

        var (ip, port, _) = GetFriendServer();
        var old = fsc.friend_server_connection;
        if (old != null) old.Disconnect();

        // 25 kbps cap and ipv4 mirror what Start_1 builds.
        fsc.friend_server_connection =
            new Connection(IpType, ip, port, Connection.parent_t.FriendServerBackend, 25);
        fsc.ConnectToFriendServer();

        HAMHMod.Logger.LogInfo($"[HAMH-NET] Reconnecting to friend server {ip}:{port}");
        return true;
    }

    /// <summary>Same path the friends screen takes when you tap a public server.</summary>
    public static bool JoinGameServer(string ip, int port)
    {
        var gsc = GameServerConnector.Instance;
        if (gsc == null) return false;

        var popup = PopupControl.Instance;
        if (popup != null) popup.ShowConnecting($"Connecting to {ip}:{port}");

        gsc.ConnectToGameServer(ip, IpType, port, "");
        HAMHMod.Logger.LogInfo($"[HAMH-NET] Joining game server {ip}:{port}");
        return true;
    }

    /// <summary>Splits "ip", "ip:port" or "host:port" — port falls back to defaultPort.</summary>
    public static bool TryParseEndpoint(string text, int defaultPort, out string ip, out int port)
    {
        ip = "";
        port = defaultPort;
        if (string.IsNullOrWhiteSpace(text)) return false;

        text = text.Trim();
        int colon = text.LastIndexOf(':');
        if (colon < 0)
        {
            ip = text;
            return true;
        }

        ip = text[..colon];
        return ip.Length > 0 && int.TryParse(text[(colon + 1)..], out port) && port is > 0 and <= 65535;
    }
}
