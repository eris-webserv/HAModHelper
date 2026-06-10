using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Systems;
using HarmonyLib;

namespace HAModHelper.GamePlugin.Networking;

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

        if (opcode != NetworkManager.OpModHello && opcode != NetworkManager.OpModChannel)
            return true;

        incoming.GetByte(); // consume the opcode for real
        try
        {
            NetworkManager.Instance.HandleCustomPacket(opcode, incoming);
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-NET] Failed to handle custom packet 0x{opcode:X2}: {e}");
        }
        return false;
    }

    // JOIN_CONFIRMED marks the end of the login flow — the server knows our
    // username from here on, so this is the earliest valid MOD_HELLO moment
    // (and it recurs on every reconnect, which re-sends the hello as the
    // protocol requires).
    static void Postfix(byte __state)
    {
        if (__state != NetworkManager.OpJoinConfirmed) return;
        try
        {
            NetworkManager.Instance.OnJoinedServer();
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-NET] MOD_HELLO send failed: {e}");
        }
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

        if (opcode != NetworkManager.OpModHello && opcode != NetworkManager.OpModChannel)
            return true;

        incoming.GetByte();
        try
        {
            if (opcode == NetworkManager.OpModHello)
                NetworkManager.Instance.HandleFriendServerWelcome(incoming);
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
