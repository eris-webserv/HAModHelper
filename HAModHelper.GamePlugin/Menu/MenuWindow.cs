using UnityEngine;
using UnityEngine.UI;
using UniverseLib;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using HAModHelper.GamePlugin.Core;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed partial class MenuWindow
{
    static readonly Color Red = new(.88f, .26f, .25f);
    static readonly Color Ink = new(.045f, .14f, .22f);
    static readonly Color Accent = new(.04f, .49f, .59f);
    static readonly Color Muted = new(.67f, .83f, .91f);
    static readonly string[] Tabs = ["Mods", "Mod Config", "Online", "Settings"];

    readonly ModSelection mods = new();
    readonly Font font;
    readonly Sprite buttonSprite;
    readonly Color green;
    readonly Action discard;
    readonly GameObject frame, navigation;
    readonly Text status;
    readonly ButtonRef save, undo;
    readonly List<ButtonRef> tabs = new();
    GameObject body = null!;
    GameObject? dialog;
    int tab;

    internal MenuWindow(Transform root, Texture2D logo, Action discard)
    {
        this.discard = discard;
        original = selected = CurrentServer();
        custom = CustomText();
        var panel = root.Find("Window").GetComponent<Image>();
        var rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(0, -10);
        float scale = Mathf.Min(1, root.GetComponent<RectTransform>().rect.width / 1024f);
        rect.sizeDelta = new Vector2(980, 672);
        rect.localScale = Vector3.one * (.95f * scale);
        panel.sprite = RuntimeHelper.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == "rounded-rect");
        panel.type = Image.Type.Sliced;
        panel.pixelsPerUnitMultiplier = 1.625f;
        panel.color = new Color(.1485f, .3189f, .4434f, .8314f);
        frame = panel.gameObject;
        var back = root.Find("Back").GetComponent<Image>();
        back.transform.SetParent(rect, false);
        Place(back.gameObject, 896, 10, 70, 70);
        back.color = Color.clear;
        var cross = back.transform.Find("Label").GetComponent<Text>();
        cross.text = "×";
        cross.color = new Color(1, .31f, .31f);
        cross.fontSize = 58;
        cross.fontStyle = FontStyle.Bold;

        var register = ResourceControl.Instance.LoadWindowSynchronously("FRIENDS-register");
        var source = register.transform.Find("button/Image").GetComponent<Image>();
        font = register.transform.Find("button/Text").GetComponent<Text>().font;
        buttonSprite = source.sprite;
        green = source.color;
        Box(frame, "Main", 0, 88, 980, 496, new Color(.01f, .045f, .085f, .44f));
        navigation = Box(frame, "Navigation", 0, 0, 980, 672, Color.clear);
        var pineapple = UIFactory.CreateUIObject("Pineapple", navigation).AddComponent<RawImage>();
        pineapple.texture = logo;
        pineapple.raycastTarget = false;
        Place(pineapple.gameObject, 28, 13, 62f * logo.width / logo.height, 62);
        Label(navigation, "HAMH", 84, 10, 220, 65, 40);
        for (int i = 0; i < Tabs.Length; i++)
        {
            int index = i;
            var tabButton = Button(navigation, Tabs[i], 26, 110 + 60 * i, 163, 46, Ink, () => Select(index));
            tabButton.ButtonText.fontSize = 21;
            tabs.Add(tabButton);
        }
        Box(navigation, "Divider", 208, 108, 1, 454, new Color(.55f, .8f, 1f, .2f));
        status = Label(navigation, "", 26, 598, 466, 58, 18);
        undo = Button(navigation, "Undo changes", 504, 600, 200, 54, Red, Undo);
        save = Button(navigation, "Save", 720, 600, 236, 54, green, () => RequestSave(false));
        Select(0);
    }

    void Select(int index)
    {
        tab = index;
        selectedConfig = null;
        browsing = null;
        showBrowser = showQueue = false;
        listOffset = 0;
        for (int i = 0; i < tabs.Count; i++)
            RuntimeHelper.SetColorBlockAuto(tabs[i].Component, i == tab ? Accent : Ink);
        Draw();
    }

    void Draw()
    {
        CancelChecks();
        if (body != null)
        {
            body.SetActive(false);
            UnityEngine.Object.Destroy(body);
        }
        body = Box(navigation, "Page", 230, 106, 728, 464, Color.clear);
        UpdateFooter();
        switch (tab)
        {
            case 0 when showBrowser: DrawBrowser(); break;
            case 0: DrawMods(); break;
            case 1: DrawModConfig(); break;
            case 2: DrawOnline(); break;
            case 3: DrawSettings(); break;
        }
    }

    bool RequiresRestart => mods.Changes > 0 || edits.Keys.Any(key => key.Option.RestartRequired);
    string SaveLabel => RequiresRestart ? "Save & Quit" : "Save";

    void UpdateFooter()
    {
        save.ButtonText.text = SaveLabel.ToUpperInvariant();
        bool enabled = Changes > 0;
        foreach (var action in new[] { undo, save })
        {
            action.Component.interactable = enabled;
            action.ButtonText.color = enabled ? Color.white : new Color(.78f, .78f, .78f);
            action.GameObject.GetComponent<Shadow>().enabled = enabled;
        }
        status.text = enabled ? $"Unsaved changes: {Changes}" :
            tab == 0 && !mods.Available ? "Mod filter missing. Toggles unavailable." : "No pending changes";
    }

    RectTransform ScrollList(int height, float offset = 0)
    {
        const int visible = 400;
        var view = Box(body, "Viewport", 0, 64, 714, visible, Color.clear);
        view.AddComponent<Image>().color = Color.clear;
        view.AddComponent<RectMask2D>();
        var content = Box(view, "Content", 0, 0, 714, Math.Max(visible, height), Color.clear)
            .GetComponent<RectTransform>();
        if (height <= visible) return content;

        var scroll = view.AddComponent<ScrollRect>();
        scroll.viewport = view.GetComponent<RectTransform>();
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40;

        var track = UIFactory.CreateScrollbar(body, "Scroll", out var bar);
        Place(track, 718, 64, 10, visible);
        track.GetComponent<Image>().color = Ink;
        bar.SetDirection(Scrollbar.Direction.BottomToTop, false);
        bar.handleRect.GetComponent<Image>().color = Color.white;
        RuntimeHelper.SetColorBlockAuto(bar, Accent);
        scroll.verticalScrollbar = bar;
        content.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, height - visible));
        return content;
    }

    static void SetToggle(ButtonRef button, string label, Color color)
    {
        button.ButtonText.text = label;
        RuntimeHelper.SetColorBlockAuto(button.Component, color);
        button.GameObject.GetComponent<Shadow>().effectColor = color * .47f;
    }

    void DrawMods()
    {
        int count = mods.Plugins.Length;
        Label(body, $"Installed mods  /  {count}", 14, 0, 490, 52, 25);
        Button(body, "Browse", 540, 2, 174, 45, Accent, () => { showBrowser = true; Draw(); });
        if (count == 0)
        {
            Label(body, "No additional plugins installed", 14, 60, 700, 40, 25);
            return;
        }
        var list = ScrollList(count * 100);
        for (int i = 0; i < count; i++)
        {
            var info = mods.Plugins[i].Metadata;
            string id = info.GUID;
            var row = Box(list.gameObject, id, 0, 5 + i * 100, 714, 90, Ink);
            var mod = mods.Find(id);
            var left = 16;
            if (mod?.Info?.Icon is { } icon && icon != null)
            {
                var image = UIFactory.CreateUIObject("Icon", row).AddComponent<Image>();
                image.sprite = icon;
                image.preserveAspect = true;
                image.raycastTarget = false;
                Place(image.gameObject, 16, 15, 60, 60);
                left = 90;
            }
            Label(row, $"{mod?.ModName ?? info.Name}   v{info.Version}", left, 6, 418 - left, 39, 21);
            var description = Label(row, "", left, 46, 418 - left, 32, 17,
                mod != null && mod.Info == null ? new Color(1, .74f, .32f) : Muted);
            if (mod?.Info is { } meta) Preview(description, meta.Description, 418 - left);
            else description.text = mod == null ? "Disabled" : "Warning: unregistered plugin";
            Button(row, "Info", 430, 18, 98, 54, Accent, () => ShowInfo(info, mod));
            string Caption() => (mods.Enabled(id) ? "ENABLED" : "DISABLED") + (mods.Changed(id) ? " *" : "");
            Color Tint() => mods.Enabled(id) ? green : new Color(.24f, .3f, .37f);
            ButtonRef toggle = null!;
            toggle = Button(row, Caption(), 542, 18, 168, 54, Tint(), () =>
            {
                mods.Toggle(id);
                SetToggle(toggle, Caption(), Tint());
                UpdateFooter();
            });
            toggle.Component.interactable = mods.Available;
        }
    }

    static void Preview(Text label, string? description, int width)
    {
        string line = string.IsNullOrWhiteSpace(description) ? "No description provided." :
            description.Trim().ReplaceLineEndings(" ");
        label.resizeTextForBestFit = false;
        label.text = line;
        if (label.preferredWidth <= width) return;

        var starts = System.Globalization.StringInfo.ParseCombiningCharacters(line);
        int low = 0, high = starts.Length;
        while (low + 1 < high)
        {
            int mid = (low + high) / 2;
            label.text = line[..starts[mid]] + "...";
            if (label.preferredWidth <= width) low = mid;
            else high = mid;
        }
        label.text = line[..starts[low]].TrimEnd() + "...";
    }

    static string SideLabel(ModSide side) => side == ModSide.Both ? "Both sides" : "Client only";

    void ShowInfo(BepInEx.BepInPlugin plugin, ModData? mod)
    {
        navigation.SetActive(false);
        dialog = Box(frame, "Info", 0, 0, 980, 672, Color.clear);
        Label(dialog, mod?.ModName ?? plugin.Name, 34, 10, 814, 65, 36);
        Label(dialog, $"Version {plugin.Version}   /   {plugin.GUID}", 44, 114, 890, 45, 22, Muted);
        string side = mod == null ? "Unknown while disabled" :
            mod.Info == null ? "Client only (assumed)" : SideLabel(mod.Side);
        Label(dialog, $"Required on: {side}", 44, 178, 890, 46, 24);
        string? description = mod?.Info?.Description;
        Label(dialog, string.IsNullOrWhiteSpace(description) ? "No description provided." : description,
            44, 256, 888, 292, 22).alignment = TextAnchor.UpperLeft;
        Button(dialog, "Back", 26, 600, 190, 54, Accent, Cancel);
    }

    GameObject Confirmation(string question)
    {
        var overlay = Box(frame, "Confirm", 0, 0, 980, 672, new Color(0, .03f, .06f, .88f));
        var panel = frame.GetComponent<Image>();
        var shade = overlay.GetComponent<Image>();
        shade.sprite = panel.sprite;
        shade.type = panel.type;
        shade.pixelsPerUnitMultiplier = panel.pixelsPerUnitMultiplier;
        Label(overlay, question, 75, 146, 830, 158, 30).alignment = TextAnchor.MiddleCenter;
        return overlay;
    }

    internal bool ConfirmExit()
    {
        if (dialog != null) { Cancel(); return true; }
        if (Changes == 0) return false;
        dialog = Confirmation("Save your changes before leaving?");
        Button(dialog, "Cancel", 142, 326, 164, 60, Red, Cancel);
        Button(dialog, "Exit unsaved", 322, 326, 220, 60, Ink, discard);
        Button(dialog, SaveLabel, 558, 326, 275, 60, green, () => RequestSave(true));
        return true;
    }

    void Cancel()
    {
        download?.Cancel();
        download?.Dispose();
        download = null;
        if (passwordField != null) passwordField.Text = "";
        passwordField = null;
        UnityEngine.Object.Destroy(dialog);
        dialog = null;
        navigation.SetActive(true);
    }

    void RequestSave(bool exit)
    {
        if (dialog != null) Cancel();
        if (!RequiresRestart)
        {
            Save(exit);
            return;
        }

        dialog = Confirmation("This will close the game. Are you sure?");
        Button(dialog, "Cancel", 202, 326, 275, 60, Red, Cancel);
        Button(dialog, "Save & Quit", 503, 326, 275, 60, green, () => Save(true));
    }

    void Save(bool exit, bool restart = false)
    {
        if (dialog != null) Cancel();
        bool quit = restart || RequiresRestart;
        var before = MenuSettings.Current;
        try
        {
            if (Changes != 0) Commit();
            original = selected;
            UpdateFooter();
            if (quit)
            {
                status.text = "Saved. Quitting...";
                Quit();
                return;
            }

            ApplySavedSettings(before);
            status.text = "Saved.";
            if (exit) discard();
        }
        catch (Exception e)
        {
            if (pendingLogin != null)
            {
                status.text = "Could not save. Check your account and mod settings.";
                return;
            }
            status.text = Changes != 0 ? e.Message : quit
                ? "Saved. Please quit manually." : "Saved.";
            HAMHMod.Logger.LogWarning($"[ModMenu] {e}");
        }
    }

    void Commit()
    {
        var next = draft with
        {
            FriendServer = selected == original ? MenuSettings.Current.FriendServer : selected.ToString(),
            Disabled = mods.Validate(),
            ModConfig = ConfigSnapshot()
        };
        var previous = pendingLogin == null ? null : FriendLogin.Read();
        try
        {
            pendingLogin?.Write();
            if (next != MenuSettings.Current) next.Save();
            draft = MenuSettings.Current with { };
            PublishConfig();
            mods.Undo();
            pendingLogin = null;
        }
        catch
        {
            previous?.Write();
            throw;
        }
    }

    internal static void Quit() // this entire method gives me great pain
    {
        var player = AndroidJNISafe.FindClass("com/unity3d/player/UnityPlayer");
        var field = AndroidJNISafe.GetStaticFieldID(player, "currentActivity", "Landroid/app/Activity;");
        var activity = AndroidJNISafe.GetStaticObjectField(player, field);
        var type = AndroidJNISafe.GetObjectClass(activity);
        var finish = AndroidJNISafe.GetMethodID(type, "finishAndRemoveTask", "()V");
        AndroidJNISafe.CallVoidMethod(activity, finish, Array.Empty<jvalue>());
    }

    static void Place(GameObject obj, float x, float y, float w, float h)
    {
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, -y);
    }

    static GameObject Box(GameObject parent, string name, int x, int y, int w, int h, Color color)
    {
        var obj = UIFactory.CreateUIObject(name, parent);
        Place(obj, x, y, w, h);
        if (color.a > 0) obj.AddComponent<Image>().color = color;
        return obj;
    }

    Text Label(GameObject parent, string value, int x, int y, int w, int h, int size, Color? color = null)
    {
        var text = UIFactory.CreateLabel(parent, "Label", value, TextAnchor.MiddleLeft, color ?? Color.white, false, size);
        text.font = font;
        text.raycastTarget = false;
        text.resizeTextForBestFit = true;
        text.resizeTextMaxSize = size;
        text.resizeTextMinSize = 13;
        Place(text.gameObject, x, y, w, h);
        return text;
    }

    ButtonRef Button(GameObject parent, string label, int x, int y, int w, int h, Color color, Action click)
    {
        var button = UIFactory.CreateButton(parent, label, label, color);
        var image = button.GameObject.GetComponent<Image>();
        RuntimeHelper.SetColorBlock(button.Component, disabled: new Color(.33f, .33f, .33f));
        image.sprite = buttonSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 4;
        var shadow = image.gameObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(0, -3);
        shadow.effectColor = color * .47f;
        var text = button.ButtonText;
        text.font = font;
        text.text = label.ToUpperInvariant();
        text.fontSize = 24;
        text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -1);
        int created = Time.frameCount;
        float ready = Time.unscaledTime + .15f;
        button.OnClick += () =>
        {
            if (Time.frameCount > created && Time.unscaledTime >= ready && button.GameObject.activeInHierarchy)
                click();
        };
        Place(button.GameObject, x, y, w, h);
        return button;
    }
}
