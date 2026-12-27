using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Systems;
using HarmonyLib;

namespace HAModHelper.GamePlugin.Networking;

[HarmonyPatch(typeof(FriendServerConnector), nameof(FriendServerConnector.OnDisconnected))]
internal static class FriendDisconnectPatch
{
    static void Postfix() => NetworkManager.Instance.FriendsDisconnected();
}

/// <summary>
/// Makes a HAMP server kick show its real reason instead of "Lost connection
/// to Host".
///
/// The server sends a hamp:core kick notice and then drops the socket. The
/// client detects the drop as a *hard* disconnect, and
/// <c>GameServerConnector.OnDisconnected(true)</c> hardcodes
/// <c>disconnected_string = "Lost connection to Host"</c>. It then calls
/// GoToMenu, whose async save/scene-load eventually reaches
/// MenuController.Start_1 — which shows whatever <c>disconnected_string</c>
/// holds via <c>PopupControl.ShowMessage</c> and then clears it.
///
/// We run as a *postfix*: after OnDisconnected (and its hardcoded write) has
/// finished but well before the async menu load reads the field, we overwrite
/// <c>disconnected_string</c> with the pending kick reason. Last writer wins,
/// and we don't depend on mutating the method's by-ref argument (which
/// HarmonyX does not reliably propagate for IL2CPP primitives).
/// </summary>
[HarmonyPatch(typeof(GameServerConnector), nameof(GameServerConnector.OnDisconnected))]
internal static class GameServerOnDisconnectedPatch
{
    static void Postfix(GameServerConnector __instance)
    {
        var reason = NetworkManager.Instance.ConsumePendingKickReason();
        NetworkManager.Instance.ResetSession();
        if (string.IsNullOrEmpty(reason))
            return;

        try
        {
            __instance.disconnected_string = reason;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Game" && PopupControl.Instance != null)
            {
                PopupControl.Instance.ShowMessage(reason, PopupControl.context.message);
                __instance.disconnected_string = "";
            }
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-NET] Failed to set kick disconnect reason: {e}");
        }
    }
}
