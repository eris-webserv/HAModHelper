using HAModHelper.GamePlugin.Networking.Systems;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using Object = UnityEngine.Object;

namespace HAModHelper.GamePlugin.Moderation;

[HarmonyPatch(typeof(FriendServerInterface))]
internal static partial class ModeratorMenu
{
    static GameObject? launcher, serverStar, panel, friends;
    static bool serverMode, utilities;
    static GameObject body = null!;
    static ButtonRef playersTab = null!, reportsTab = null!;
    static readonly Color Ink = new(.045f, .14f, .22f);
    static readonly Color Muted = new(.67f, .83f, .91f);
    static readonly Color Green = new(.24f, .68f, .4f);
    static NetworkManager Network => NetworkManager.Instance;
    static Text? result;
    static readonly Color Blue = new(.04f, .49f, .59f);
    static readonly Color Red = new(.88f, .26f, .25f);
    internal static bool Open => panel != null;

    [HarmonyPostfix, HarmonyPatch(nameof(FriendServerInterface.ChangeFriendScreen))]
    static void ScreenChanged(FriendServerInterface.friend_window_screen new_screen)
    {
        if (new_screen == FriendServerInterface.friend_window_screen.friend_list) Refresh();
        else Hide();
    }

    [HarmonyPrefix, HarmonyPatch(nameof(FriendServerInterface.OnCloseFriendScreen))]
    static void Hide()
    {
        Close();
        if (launcher != null) Object.Destroy(launcher);
        if (serverStar != null) Object.Destroy(serverStar);
        launcher = serverStar = null;
    }

    internal static void Refresh()
    {
        if (Open && !(serverMode ? Network.IsServerModerator : Network.IsGlobalModerator)) Close();
        if (!Network.IsGlobalModerator && !Network.IsServerModerator) { Hide(); return; }
        var ui = FriendServerInterface.Instance;
        var windows = WindowPrefabsControl.Instance;
        if (ui == null || ui.curr_screen != FriendServerInterface.friend_window_screen.friend_list ||
            windows == null || !windows.prefab_screens_instantiated.ContainsKey("FRIENDS-friends_list")) return;
        var screen = windows.GetScreen("FRIENDS-friends_list");
        if (screen == null) return;
        Star(ref launcher, screen, false, Network.IsGlobalModerator);
        Star(ref serverStar, screen, true, Network.IsServerModerator);
    }

    static void Star(ref GameObject? star, GameObject screen, bool server, bool visible)
    {
        if (star != null && star.transform.parent == screen.transform && visible) return;
        if (star != null) Object.Destroy(star);
        star = null;
        if (!visible) return;
        var icon = Menu.Systems.MenuWindow.AddStar(screen);
        if (icon == null) return;
        star = icon.gameObject;
        Place(star, server ? 432 : -432, 356, 80, 80);
        if (server) icon.color = new Color(.34f, 1f, .42f);
        icon.raycastTarget = true;
        var button = star.AddComponent<Button>();
        button.targetGraphic = icon;
        button.onClick.AddListener((Action)(() => ShowPanel(server)));
    }

    static RectTransform Place(GameObject obj, float x, float y, float w, float h)
    {
        var r = obj.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(x, y);
        return r;
    }

    static Font Font => WindowControl.Instance.miniwindow_header_L.font;

    static ButtonRef Button(GameObject parent, string label, int x, int y, int width, Color color, Action click)
    {
        var b = UIFactory.CreateButton(parent, label, label, color);
        Place(b.GameObject, x, y, width, 70);
        var face = b.GameObject.GetComponent<Image>();
        face.sprite = ResourceControl.Instance.LoadWindowSynchronously("FRIENDS-register")
            .transform.Find("button/Image").GetComponent<Image>().sprite;
        face.type = Image.Type.Sliced;
        face.pixelsPerUnitMultiplier = 4;
        b.ButtonText.font = Font;
        b.ButtonText.fontSize = width < 170 ? 26 : 30;
        int created = Time.frameCount;
        b.OnClick += () =>
        {
            if (Time.frameCount > created && b.GameObject.activeInHierarchy) click();
        };
        return b;
    }

    static void Close()
    {
        request++;
        ClearAccount();
        if (panel != null) Object.Destroy(panel);
        if (friends != null)
        {
            friends.SetActive(true);
            if (WindowControl.Instance != null) WindowControl.Instance.ShowMiniwindowHeaders();
        }
        panel = friends = null;
        serverMode = utilities = false;
        result = null;
        query = "";
        playerPage = reportPage = 0;
    }

    static void ShowPanel(bool server)
    {
        var star = server ? serverStar : launcher;
        if (Open || star == null || !(server ? Network.IsServerModerator : Network.IsGlobalModerator)) return;
        serverMode = server;
        friends = star.transform.parent.gameObject;
        var win = WindowControl.Instance;
        win.HideMiniwindowHeaders();
        panel = UIFactory.CreateUIObject("Moderator", friends.transform.parent.gameObject);
        Place(panel, 0, 0, 100, 100);
        friends.SetActive(false);

        var title = UIFactory.CreateUIObject("Title", panel).AddComponent<Image>();
        title.sprite = win.miniwindow_header_L_bg.sprite;
        title.type = Image.Type.Sliced;
        title.color = win.miniwindow_header_L_bg.color;
        Place(title.gameObject, 0, 356, 475, 112);
        Label(title.gameObject, server ? "Server Moderator" : "Moderator", 0, 0, 440, 52, TextAnchor.MiddleCenter);
        playersTab = Button(panel, "Players", -444, 200, 220, Blue, () => Players());
        reportsTab = Button(panel, server ? "Utilities" : "Reports", -444, 112, 220, Ink,
            () => { if (server) Utilities(); else Reports(); });
        Button(panel, "Friends", -444, -329, 220, Blue, Close);
        var line = UIFactory.CreateUIObject("Divider", panel).AddComponent<Image>();
        line.color = new Color(.55f, .8f, 1, .3f);
        Place(line.gameObject, -313, -43, 2, 640);
        Players();
    }

    static Text Label(GameObject parent, string text, int x, int y, int width, int size = 28,
        TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
    {
        var label = UIFactory.CreateLabel(parent, "Label", text, align, color ?? Color.white, false, size);
        label.font = Font;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 16;
        label.resizeTextMaxSize = size;
        Place(label.gameObject, x, y, width, size + 20);
        return label;
    }

    static InputFieldRef Field(string label, int x, int y, int width, int limit)
    {
        var field = UIFactory.CreateInputField(body, label, label);
        Place(field.GameObject, x, y, width, 68);
        field.Component.characterLimit = limit;
        field.Component.textComponent.font = field.PlaceholderText.font = Font;
        field.Component.textComponent.fontSize = field.PlaceholderText.fontSize = 26;
        field.Component.textComponent.supportRichText = false;
        return field;
    }

    static void Page(bool reports)
    {
        request++;
        ClearAccount();
        if (body != null) { body.SetActive(false); Object.Destroy(body); }
        utilities = serverMode && reports;
        body = UIFactory.CreateUIObject("Content", panel!);
        Place(body, 128, -45, 838, 640);
        UniverseLib.RuntimeHelper.SetColorBlockAuto(playersTab.Component, reports ? Ink : Blue);
        UniverseLib.RuntimeHelper.SetColorBlockAuto(reportsTab.Component, reports ? Blue : Ink);
        result = Label(body, "", 0, -276, 810, 24, TextAnchor.MiddleCenter);
    }

    static RectTransform Scroll(int height)
    {
        const int visible = 445;
        var view = UIFactory.CreateUIObject("List", body);
        var rect = Place(view, 0, 0, 832, visible);
        view.AddComponent<Image>().color = Color.clear;
        view.AddComponent<RectMask2D>();
        var content = UIFactory.CreateUIObject("Rows", view).GetComponent<RectTransform>();
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(810, Math.Max(height, visible));
        if (height <= visible) return content;
        var scroll = view.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = rect;
        scroll.horizontal = false;
        scroll.scrollSensitivity = 50;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var track = UIFactory.CreateScrollbar(body, "Scroll", out var bar);
        Place(track, 410, 0, 14, visible);
        track.GetComponent<Image>().color = Ink;
        bar.SetDirection(Scrollbar.Direction.BottomToTop, false);
        bar.handleRect.GetComponent<Image>().color = Color.white;
        UniverseLib.RuntimeHelper.SetColorBlockAuto(bar, Blue);
        scroll.verticalScrollbar = bar;
        return content;
    }

    static GameObject Row(GameObject list, int i, string title, string subtitle)
    {
        var row = UIFactory.CreateUIObject("Entry", list);
        var rect = Place(row, 0, -52 - 108 * i, 788, 98);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
        row.AddComponent<Image>().color = Ink;
        Label(row, title, -87, 20, 575, 30);
        Label(row, subtitle, -87, -21, 575, 23, color: Muted);
        return row;
    }

    internal static void Result(string message)
    {
        if (Open && result != null) result.text = message;
    }
}
