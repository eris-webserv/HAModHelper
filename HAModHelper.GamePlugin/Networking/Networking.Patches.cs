using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Systems;
using HarmonyLib;

namespace HAModHelper.GamePlugin.Networking;

[HarmonyPatch(typeof(Connection), "TryConnect")]
internal static class FriendEndpointPatch
{
    static void Prefix(Connection __instance)
    {
        if (__instance.parent != Connection.parent_t.FriendServerBackend) return;
        var (host, port, _) = ServerControl.GetFriendServer();
        __instance.ip = host;
        __instance.port = port;
    }
}

/// <summary>
/// Splices the custom packet layer into the game server receive path.
/// 0xE0/0xE1 are consumed here and never reach the vanilla switch; everything
/// else passes through untouched (the opcode is only peeked, the packet's
/// read_iterator is not advanced).
/// </summary>
[HarmonyPatch(typeof(GameServerReceiver), nameof(GameServerReceiver.OnReceive))]
internal static class GameServerOnReceivePatch
{
    static bool Prefix(Packet incoming, out byte __state)
    {
        __state = 0;
        if (incoming == null) return true;
        var data = incoming.incoming_data;
        if (data == null) return true;
        int pos = incoming.read_iterator;
        if (pos < 0 || pos >= data.Length) return true;

        byte opcode = data[pos];
        __state = opcode;

        // Queue HELLO before vanilla sends initial player data.
        if (opcode == NetworkManager.OpJoinConfirmed)
        {
            try
            {
                NetworkManager.Instance.OnJoinedServer();
            }
            catch (Exception e)
            {
                HAMHMod.Logger.LogError($"[HAMH-NET] MOD_HELLO send failed: {e}");
            }
            return true;
        }

        if (opcode is not (NetworkManager.OpModHello or NetworkManager.OpModChannel or NetworkManager.OpAccessDenied))
            return true;

        incoming.GetByte();
        try
        {
            if (opcode == NetworkManager.OpAccessDenied) NetworkManager.Instance.Denied(incoming, true);
            else NetworkManager.Instance.HandleCustomPacket(opcode, incoming);
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-NET] Failed to handle custom packet 0x{opcode:X2}: {e}");
        }
        return false;
    }
}

/// <summary>
/// Friend server counterpart: MOD_WELCOME (0xE0) is consumed here, and the
/// hello goes out once LOGIN_SUCCESS (0x0B) lands. The friend server defines
/// no mod channels yet, so a stray 0xE1 is consumed and dropped.
/// </summary>
[HarmonyPatch(typeof(FriendServerReceiver), nameof(FriendServerReceiver.OnReceive))]
internal static class FriendServerOnReceivePatch
{
    static bool Prefix(Packet incoming, out byte __state)
    {
        __state = 0;
        if (incoming == null) return true;
        var data = incoming.incoming_data;
        if (data == null) return true;
        int pos = incoming.read_iterator;
        if (pos < 0 || pos >= data.Length) return true;

        byte opcode = data[pos];
        __state = opcode;

        if (opcode is not (NetworkManager.OpModHello or NetworkManager.OpModChannel
            or NetworkManager.OpAccessDenied or NetworkManager.OpModeration or NetworkManager.OpReview)) return true;

        incoming.GetByte();
        try
        {
            var manager = NetworkManager.Instance;
            if (opcode == NetworkManager.OpModHello) manager.HandleFriendServerWelcome(incoming);
            if (opcode == NetworkManager.OpAccessDenied) manager.Denied(incoming, false);
            if (opcode == NetworkManager.OpModeration) manager.ModerationResult(incoming);
            if (opcode == NetworkManager.OpReview) manager.ReviewResult(incoming);
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-NET] Failed to handle friend server packet 0x{opcode:X2}: {e}");
        }
        return false;
    }

    static void Postfix(byte __state)
    {
        if (__state != NetworkManager.OpFriendLoginSuccess) return;
        try
        {
            NetworkManager.Instance.OnFriendServerLogin();
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-NET] Friend server MOD_HELLO send failed: {e}");
        }
    }
}

/// <summary>
/// The address lives in Connection's private fields, so we grab it on the way in.
/// </summary>
[HarmonyPatch(typeof(GameServerConnector), nameof(GameServerConnector.ConnectToGameServer))]
internal static class ConnectToGameServerPatch
{
    static void Prefix(string ip_address, int port)
    {
        ServerControl.GameServerIp = ip_address ?? "";
        ServerControl.GameServerPort = port;
    }
}

/// <summary>
/// Re-appends the server build line whenever the friends list redraws —
/// vanilla rewrites the "Logged in as:" label from scratch each time.
/// </summary>
[HarmonyPatch(typeof(FriendServerInterface), nameof(FriendServerInterface.RedrawFriendsList))]
internal static class FriendsListServerLabelPatch
{
    static void Postfix()
    {
        try
        {
            NetworkManager.Instance.UpdateFriendsListServerLabel();
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-NET] Friends list label update failed: {e}");
        }
    }
}
