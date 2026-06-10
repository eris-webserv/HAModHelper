using HAModHelper.GamePlugin.Networking.Systems;
using UnityEngine.UI;

namespace HAModHelper.GamePlugin.PublicServer.Systems;

/// <summary>
/// Restores <c>CustomTeleporterControl.LayoutAsPublicServer</c>, which the dev
/// deleted between client 200597 and 200613 (see
/// docs/protocol/VERSION_DIFF_200597_200613.md in the HAMP repo).
///
/// In 200597 the teleporter miniwindow re-skinned itself into a "Player
/// Portals" browser whenever <c>GameServerConnector.is_public_server</c> was
/// set. 200613 removed both that field and this layout method, so on a HAMP
/// server the teleporter window renders in plain single-player layout. We
/// reproduce the original method's observable effects with named interop
/// members (the 200597 decomp used raw field offsets that have since shifted —
/// e.g. inventory_ctr.crafting_Tab moved 0x428 → 0x430) and gate on
/// <see cref="NetworkManager.IsHAMPServer"/>, the modern analog of
/// is_public_server.
///
/// Faithful reproduction of the five operations from the 200597 decomp:
///   1. show  WindowControl.miniwindow_header_L_bg
///   2. hide  WindowControl.miniwindow_header_R_bg
///   3. set   WindowControl.miniwindow_header_L.text = "Player Portals"
///   4. show  inventory_ctr.crafting_Tab + LayOutCraftingTab(normal)
///   5. show  CustomTeleporterControl.tele_search_button
/// </summary>
public static class PublicServerLayout
{
    public const string HeaderText = "Player Portals";

    /// <summary>
    /// Applies the public-server teleporter layout. No-ops (and never throws)
    /// when the relevant singletons or UI fields are not present yet, so it is
    /// safe to call from any teleporter-window entry point.
    /// </summary>
    public static void Apply()
    {
        var win = WindowControl.Instance;
        var inv = inventory_ctr.Instance;
        var tele = CustomTeleporterControl.Instance;
        if (win == null || inv == null || tele == null)
            return;

        // 1 + 2 — left header background shown, right hidden. These are the
        // public-server header chrome; the normal teleporter window leaves
        // both at their default state.
        if (win.miniwindow_header_L_bg != null)
            win.miniwindow_header_L_bg.gameObject.SetActive(true);
        if (win.miniwindow_header_R_bg != null)
            win.miniwindow_header_R_bg.gameObject.SetActive(false);

        // 3 — relabel the left header. miniwindow_header_L is a UnityEngine.UI.Text.
        Text? header = win.miniwindow_header_L;
        if (header != null)
            header.text = HeaderText;

        // 4 — activate the crafting tab object and lay the strip out in the
        // normal style (the teleporter list reuses the crafting tab's layout).
        if (inv.crafting_Tab != null)
            inv.crafting_Tab.SetActive(true);
        inv.LayOutCraftingTab(inventory_ctr.background_strip_layout.normal);

        // 5 — enable teleporter search (only meaningful when browsing a
        // server-hosted Player Portals list).
        if (tele.tele_search_button != null)
            tele.tele_search_button.SetActive(true);
    }
}
