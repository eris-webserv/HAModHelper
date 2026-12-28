using HAModHelper.GamePlugin.Networking.Events;
using HAModHelper.GamePlugin.Networking.Systems;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;

namespace HAModHelper.GamePlugin.PublicServer.Systems;

public static class PublicServerLayout
{
    public const string HeaderText = "Player Portals";
    static GameObject? setupToggle;
    static bool markedOnSave;
    static GameObject? empty;
    static int requested = -1;
    static int page;
    static bool more;
    static bool moderator;
    static Connection? acknowledged;

    internal static bool Enabled
    {
        get
        {
            if (acknowledged == null) return false;
            var game = GameServerConnector.Instance;
            var net = NetworkManager.Instance;
            return game != null && game.FullyInGame() && !game.is_host &&
                game.game_server_connection?.Pointer == acknowledged.Pointer &&
                net.IsHAMPServer && !net.IsRelay;
        }
    }

    internal static bool Open => Enabled && WindowControl.Instance != null &&
        WindowControl.Instance.curr_miniwindow == WindowControl.miniwindow_type_t.teleport &&
        CustomTeleporterControl.Instance != null && !CustomTeleporterControl.Instance.save_window_open;
    internal static bool ModTab => Open && WindowControl.Instance.curr_miniwindow_tab_selected == WindowControl.tab.left;

    internal static void Reset()
    {
        acknowledged = null;
        moderator = false;
        page = 0;
        more = false;
        Clear();
    }

    internal static void Clear()
    {
        requested = -1;
        if (empty != null) UnityEngine.Object.Destroy(empty);
        empty = null;
        ClearSetup();
    }

    static void ClearSetup()
    {
        if (setupToggle != null) UnityEngine.Object.Destroy(setupToggle);
        setupToggle = null;
        markedOnSave = false;
    }

    public static void Apply()
    {
        if (!Open) return;
        var win = WindowControl.Instance;
        var tele = CustomTeleporterControl.Instance;
        win.ShowMiniwindowHeaders();
        win.miniwindow_header_L.text = "Mod Portals";
        win.miniwindow_header_R.text = HeaderText;
        tele.tele_search_button.SetActive(!ModTab && !tele.in_search_screen);
    }

    internal static void Players()
    {
        Clear();
        CustomTeleporterControl.Instance.in_search_screen = false;
        Apply();
    }

    internal static bool Request(int number)
    {
        if (!ModTab || number is < 0 or > short.MaxValue ||
            !NetworkManager.Instance.RequestAdminTeleporterPage((short)number)) return false;
        Clear();
        var inv = inventory_ctr.Instance;
        var tele = CustomTeleporterControl.Instance;
        tele.in_search_screen = false;
        Apply();
        inv.crafting_Tab.SetActive(true);
        inv.LayOutCraftingTab(inventory_ctr.background_strip_layout.normal);
        inv.crafting_page_left.SetActive(false);
        inv.crafting_page_right.SetActive(false);
        tele.teleporter_L = tele.teleporter_mid = tele.teleporter_R = null;
        for (int i = 0; i < 3; i++) inv.instantiated_crafting_slots[i].gameObject.SetActive(false);
        requested = number;
        return true;
    }

    internal static void Move(int dir)
    {
        if (requested < 0 && ((dir == 1 && more) || (dir == -1 && page > 0))) Request(page + dir);
    }

    internal static void Receive(AdminTelePageEvent result)
    {
        if (!ModTab || requested != result.Page) return;
        requested = -1;
        var inv = inventory_ctr.Instance;
        var tele = CustomTeleporterControl.Instance;
        page = result.Page;
        more = result.HasMore;
        inv.craft_PAGE = page;
        inv.crafting_page_left.SetActive(page > 0);
        inv.crafting_page_right.SetActive(more);
        if (result.Entries.Count == 0)
        {
            if (page > 0) { Request(page - 1); return; }
            var label = UIFactory.CreateLabel(inv.crafting_Tab, "NoPortals", "No mod portals.", TextAnchor.MiddleCenter, Color.white, false, 32);
            label.font = WindowControl.Instance.miniwindow_header_L.font;
            label.raycastTarget = false;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, .5f);
            label.rectTransform.anchoredPosition = new Vector2(0, -55);
            label.rectTransform.sizeDelta = new Vector2(800, 120);
            empty = label.gameObject;
        }
        for (int i = 0; i < result.Entries.Count; i++)
        {
            var e = result.Entries[i];
            var portal = new OnlineTeleporter
            {
                title = e.Title, description = e.Description, tele_str = e.TeleStr,
                to_zone = e.ToZone, to_chunkX = e.ToChunkX, to_chunkZ = e.ToChunkZ,
                to_innerX = e.ToInnerX, to_innerZ = e.ToInnerZ, built_by = e.BuiltBy
            };
            if (i == 0) tele.teleporter_L = portal;
            else if (i == 1) tele.teleporter_mid = portal;
            else tele.teleporter_R = portal;
            inv.instantiated_crafting_slots[i].gameObject.SetActive(true);
            tele.DrawOnlineTeleporterSlot(i, portal);
        }
    }

    internal static void Status(bool allowed, HashSet<string> marked)
    {
        var game = GameServerConnector.Instance;
        if (game == null || game.game_server_connection == null) return;
        acknowledged = game.game_server_connection;
        moderator = allowed;
        game.is_moderator = allowed;
        if (!allowed) ClearSetup();
        if (!ModTab || requested >= 0) return;
        var tele = CustomTeleporterControl.Instance;
        foreach (var portal in new[] { tele.teleporter_L, tele.teleporter_mid, tele.teleporter_R })
            if (portal != null && !marked.Contains(portal.tele_str))
            {
                Request(page);
                return;
            }
    }

    internal static void Setup(bool marked)
    {
        ClearSetup();
        if (!Enabled || !moderator) return;
        var screen = WindowPrefabsControl.Instance.GetScreen("Teleport-save");
        if (screen == null) return;
        var save = screen.transform.Find("SAVE").GetComponent<Image>();
        var button = UIFactory.CreateButton(screen, "ModPortal", "", save.color);
        setupToggle = button.GameObject;
        var face = setupToggle.GetComponent<Image>();
        face.sprite = save.sprite;
        face.type = save.type;
        face.pixelsPerUnitMultiplier = save.pixelsPerUnitMultiplier;
        var rect = face.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = save.rectTransform.anchoredPosition + new Vector2(370, 0);
        rect.sizeDelta = new Vector2(370, save.rectTransform.sizeDelta.y);
        button.ButtonText.font = save.GetComponentInChildren<Text>().font;
        button.ButtonText.fontSize = 37;
        void Set(bool value)
        {
            markedOnSave = value;
            button.ButtonText.text = value ? "MOD PORTAL: ON" : "MOD PORTAL: OFF";
            UniverseLib.RuntimeHelper.SetColorBlockAuto(button.Component,
                value ? save.color : new Color(.24f, .32f, .39f));
        }
        Set(marked);
        button.OnClick += () => Set(!markedOnSave);
    }

    internal static void Saved(string zone, int chunkX, int chunkZ, int innerX, int innerZ)
    {
        if (setupToggle == null || !Enabled || !moderator) return;
        var key = FormattableString.Invariant($"{zone},{chunkX},{chunkZ},{innerX},{innerZ}");
        NetworkManager.Instance.SendChannelMessage(NetworkManager.TeleChannel, pkt =>
        {
            pkt.PutByte(3);
            pkt.PutString(key);
            pkt.PutByte((byte)(markedOnSave ? 1 : 0));
        });
        ClearSetup();
    }
}
