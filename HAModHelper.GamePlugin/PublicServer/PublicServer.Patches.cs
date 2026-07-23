using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Systems;
using HAModHelper.GamePlugin.PublicServer.Systems;
using HarmonyLib;

namespace HAModHelper.GamePlugin.PublicServer;

// Restores the call sites of the deleted CustomTeleporterControl.LayoutAsPublicServer.
//
// In 200597 four teleporter-window methods called LayoutAsPublicServer when
// GameServerConnector.is_public_server was set:
//   OnLeftMiniwindowTabPressed, PressAcceptEditTeleporter,
//   PressBackOnTeleSearch, InteractWithTeleporter
// (verified via IDA xrefs to 0x84572c). 200613 stripped both the field and the
// method, so these now fall through to the single-player teleporter layout. We
// re-apply the public-server re-skin as a postfix, gated on IsHAMPServer.
//
// NOTE (for review): we replicate only the *layout* (what LayoutAsPublicServer
// itself did). We do NOT replicate the surrounding control flow in
// OnLeftMiniwindowTabPressed — in 200597 the public-server branch also called
// RequestPageOfTeleportersByPageNumber(0,0) and returned early to skip the
// hardcoded-teleporter layout. In 200613 the online-teleporter list is already
// requested by OnRightMiniwindowTabPressed's not-host branch, so we leave that
// alone for now rather than risk a double load. If the left tab should also
// show the online list on a HAMP server, that's a follow-up decision.

/*internal static class PublicServerLayoutHook
{
    private static void TryApply()
    {
        if (NetworkManager.Instance.IsHAMPServer != true)
            return;
        try
        {
            PublicServerLayout.Apply();
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-PUBSRV] Public-server teleporter layout failed: {e}");
        }
    }

    [HarmonyPatch(typeof(CustomTeleporterControl), nameof(CustomTeleporterControl.OnLeftMiniwindowTabPressed))]
    private static class OnLeftMiniwindowTabPressedPatch
    {
        static void Postfix() => TryApply();
    }

    [HarmonyPatch(typeof(CustomTeleporterControl), nameof(CustomTeleporterControl.PressAcceptEditTeleporter))]
    private static class PressAcceptEditTeleporterPatch
    {
        static void Postfix() => TryApply();
    }

    [HarmonyPatch(typeof(CustomTeleporterControl), nameof(CustomTeleporterControl.PressBackOnTeleSearch))]
    private static class PressBackOnTeleSearchPatch
    {
        static void Postfix() => TryApply();
    }

    [HarmonyPatch(typeof(CustomTeleporterControl), nameof(CustomTeleporterControl.InteractWithTeleporter))]
    private static class InteractWithTeleporterPatch
    {
        static void Postfix() => TryApply();
    }
}*/
