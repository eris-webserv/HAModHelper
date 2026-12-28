using HAModHelper.GamePlugin.PublicServer.Systems;
using HarmonyLib;

namespace HAModHelper.GamePlugin.PublicServer;

[HarmonyPatch(typeof(CustomTeleporterControl))]
internal static class PortalTabs
{
    [HarmonyPostfix, HarmonyPatch(nameof(CustomTeleporterControl.ShowTeleporterSetup))]
    static void Setup(bool mod_tele) => PublicServerLayout.Setup(mod_tele);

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

// The native tab callbacks can be called without a valid 'this' on ARM64.
[HarmonyPatch(typeof(inventory_ctr), nameof(inventory_ctr.goto_crafting_tab))]
internal static class PortalList
{
    static bool Prefix() => !PublicServerLayout.Request(0);
}

[HarmonyPatch(typeof(GameServerSender))]
internal static class PortalLocation
{
    [HarmonyPrefix, HarmonyPatch(nameof(GameServerSender.RequestPageOfTeleportersByTeleStr))]
    static void Location()
    {
        if (PublicServerLayout.Open) PublicServerLayout.Players();
    }

    [HarmonyPrefix, HarmonyPatch(nameof(GameServerSender.RequestPageOfTeleportersByPageNumber))]
    static void Page(int page, bool in_search_page)
    {
        if (page == 0 && !in_search_page && PublicServerLayout.Open) PublicServerLayout.Players();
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
