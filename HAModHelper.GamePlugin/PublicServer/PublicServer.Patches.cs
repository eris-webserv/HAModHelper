using HAModHelper.GamePlugin.PublicServer.Systems;
using HarmonyLib;

namespace HAModHelper.GamePlugin.PublicServer;

[HarmonyPatch(typeof(CustomTeleporterControl))]
internal static class PortalTabs
{
    [HarmonyPostfix, HarmonyPatch(nameof(CustomTeleporterControl.ShowTeleporterSetup))]
    static void Setup(bool mod_tele) => PublicServerLayout.Setup(mod_tele);

    [HarmonyPrefix, HarmonyPatch(nameof(CustomTeleporterControl.OnLeftMiniwindowTabPressed))]
    static bool Left()
    {
        if (!PublicServerLayout.ModTab) return true;
        PublicServerLayout.Request(0);
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(nameof(CustomTeleporterControl.OnRightMiniwindowTabPressed))]
    static void Right()
    {
        if (PublicServerLayout.Open) PublicServerLayout.Players();
    }

    [HarmonyPostfix, HarmonyPatch(nameof(CustomTeleporterControl.PressBackOnTeleSearch))]
    static void Back(CustomTeleporterControl __instance)
    {
        if (!PublicServerLayout.Open) return;
        WindowControl.Instance.VisuallySelectRightMiniwindowTab();
        __instance.OnRightMiniwindowTabPressed();
    }

    [HarmonyPrefix, HarmonyPatch(nameof(CustomTeleporterControl.PressSearchForTeleporter))]
    static void Search()
    {
        if (PublicServerLayout.Open) PublicServerLayout.Clear();
    }
}

[HarmonyPatch(typeof(GameServerSender), nameof(GameServerSender.SendFinishedEditingTeleporter))]
internal static class PortalSave
{
    static void Postfix(string zone, int chunkX, int chunkZ, int innerX, int innerZ) =>
        PublicServerLayout.Saved(zone, chunkX, chunkZ, innerX, innerZ);
}

[HarmonyPatch(typeof(GameServerSender), nameof(GameServerSender.RequestPageOfTeleportersByTeleStr))]
internal static class PortalLocation
{
    static void Prefix()
    {
        if (PublicServerLayout.Open) PublicServerLayout.Players();
    }
}

[HarmonyPatch(typeof(inventory_ctr), nameof(inventory_ctr.crafting_inc_page))]
internal static class PortalPaging
{
    static bool Prefix(int dir)
    {
        if (!PublicServerLayout.ModTab) return true;
        PublicServerLayout.Move(dir);
        return false;
    }
}

[HarmonyPatch(typeof(CraftingSlot), nameof(CraftingSlot.OnClick))]
internal static class PortalClick
{
    static void Prefix(out bool __state)
    {
        __state = PublicServerLayout.ModTab;
        // Only the right tab reads OnlineTeleporter destinations in v200613.
        if (__state) WindowControl.Instance.curr_miniwindow_tab_selected = WindowControl.tab.right;
    }

    static void Finalizer(bool __state)
    {
        if (__state && PublicServerLayout.Open)
            WindowControl.Instance.curr_miniwindow_tab_selected = WindowControl.tab.left;
    }
}

[HarmonyPatch(typeof(WindowControl), "OnCloseMiniwindow")]
internal static class PortalClose
{
    static void Prefix(WindowControl.miniwindow_type_t to_close)
    {
        if (to_close == WindowControl.miniwindow_type_t.teleport) PublicServerLayout.Clear();
    }
}
