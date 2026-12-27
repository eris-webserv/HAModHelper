using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Core.Debug;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UniverseLib.Config;
using UniverseLib.UI;
using Bundle = UniverseLib.AssetBundle;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed class MenuManager
{
    internal static MenuManager Instance { get; } = new();

    internal bool Preflight { get; set; }
    MenuWindow? window;
    Texture2D? launcherIcon, menuLogo;
    Bundle? bundle;
    AsyncOperation? transition;
    GameObject? menu;
    Material? water;
    Image blackout = null!;
    const float FadeSeconds = .55f;
    int loadAfterFrame = -1;
    bool holdBlack;
    bool closing;
    bool previousSelection;
    readonly List<Behaviour> hidden = new();

    internal bool Open => menu != null || transition != null || blackout != null && blackout.gameObject.activeSelf;

    static byte[] Resource(string name)
    {
        using var stream = typeof(MenuManager).Assembly.GetManifestResourceStream(name)!;
        using var data = new MemoryStream();
        stream.CopyTo(data);
        return data.ToArray();
    }

    internal void AttachLauncher()
    {
        if (Preflight) return;
        var bar = GameObject.Find("Canvas - Main Buttons");
        if (bar == null || bar.transform.Find("ModMenu") != null) return;
        var more = bar.transform.Find("more_stuff")?.GetComponent<RectTransform>();
        var settings = bar.transform.Find("settings")?.GetComponent<RectTransform>();
        if (more == null || settings == null) return;
        launcherIcon ??= LoadLogo("pineapple.png");
        var obj = UIFactory.CreateUIObject("ModMenu", bar);
        var icon = obj.AddComponent<RawImage>();
        icon.texture = launcherIcon;
        icon.color = new Color(.5f, .54f, .56f);
        var rect = icon.rectTransform;
        rect.anchorMin = more.anchorMin;
        rect.anchorMax = more.anchorMax;
        rect.anchoredPosition = more.anchoredPosition * 2 - settings.anchoredPosition;
        rect.sizeDelta = new Vector2(35, 51);
        var button = obj.AddComponent<Button>();
        button.targetGraphic = icon;
        button.onClick.AddListener((Action)Show);
    }

    static Texture2D LoadLogo(string name)
    {
        var texture = new Texture2D(2, 2) { hideFlags = HideFlags.DontUnloadUnusedAsset };
        ImageConversion.LoadImage(texture, Resource(name), true);
        return texture;
    }

    internal void Initialize()
    {
        if (blackout != null) return;
        AttachLauncher();
        var ui = UniversalUI.RegisterUI("com.erisws.hamodhelper.menu", Tick);
        blackout = UIFactory.CreateUIObject("Blackout", ui.RootObject).AddComponent<Image>();
        blackout.rectTransform.anchorMin = Vector2.zero;
        blackout.rectTransform.anchorMax = Vector2.one;
        blackout.rectTransform.sizeDelta = Vector2.zero;
        blackout.color = Color.black;
        blackout.gameObject.SetActive(Preflight);
    }

    void Tick()
    {
        if (loadAfterFrame >= 0)
        {
            if (Time.frameCount <= loadAfterFrame) return;
            loadAfterFrame = -1;
            LoadMenu();
            return;
        }
        if (!closing && (transition != null || menu != null)) MenuMusic.SilenceGame();
        if (transition != null)
        {
            if (transition.isDone) FinishTransition();
            return;
        }
        if (Preflight && menu == null)
        {
            if (SceneManager.GetActiveScene().name == "Menu" && ResourceControl.Instance != null)
                LoadMenu();
            return;
        }
        if (water != null) water.SetFloat("_MenuTime", Time.unscaledTime);
        if (blackout.gameObject.activeSelf) Fade();
        if (menu != null && !closing && UniverseLib.Input.InputManager.GetKeyDown(KeyCode.Escape))
            RequestClose();
#if DEBUG
        var debug = DebugHelper.Instance.DebugUIBase;
        if (debug != null && debug.Enabled == Open) debug.Enabled = !Open;
#endif
    }

    void Fade()
    {
        if (holdBlack)
        {
            holdBlack = false;
            return;
        }

        float step = Math.Min(Time.unscaledDeltaTime, .05f) / FadeSeconds;
        float current = blackout.color.a;
        float alpha = closing ? Math.Min(1, current + step) : Math.Max(0, current - step);
        blackout.color = new Color(0, 0, 0, alpha);
        if (!closing)
        {
            if (alpha == 0) blackout.gameObject.SetActive(false);
            return;
        }

        MenuMusic.Fade(1 - alpha);
        if (alpha < 1 || menu == null) return;
        ReturnToTitle();
    }

    void FinishTransition()
    {
        transition = null;
        holdBlack = true;
        var active = SceneManager.GetActiveScene().name;
        HAMHMod.Logger.LogInfo($"[ModMenu] Active scene: {active}, loaded scenes: {SceneManager.sceneCount}");
        if (closing)
        {
            closing = false;
            RestoreUI();
            return;
        }

        try
        {
            menu = GameObject.Find(Preflight ? "HAMH PreflightInstalls" : "HAMH ModMenu");
            if (menu == null) throw new InvalidOperationException("Missing ModMenu canvas");
            menu.AddComponent<AudioListener>();
            water = menu.transform.Find("Water").GetComponent<Image>().material;
            ConfigManager.Allow_UI_Selection_Outside_UIBase = true;
            UniversalUI.EventSys.enabled = true;
            if (Preflight)
            {
                PreflightInstalls.Show(menu.transform);
                return;
            }
            menu.transform.Find("Back").GetComponent<Button>().onClick.AddListener((Action)RequestClose);
            menuLogo ??= LoadLogo("pineapple-color.png");
            window = new MenuWindow(menu.transform, menuLogo, Close);
            MenuMusic.Apply(menu);
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogWarning($"[ModMenu] Window: {e}");
            if (Preflight) { MenuWindow.Quit(); return; }
            ReturnToTitle();
        }
    }

    void HideCanvas(GameObject root)
    {
        foreach (var component in new Behaviour[] { root.GetComponent<Canvas>(), root.GetComponent<GraphicRaycaster>() })
        {
            if (component == null || !component.enabled) continue;
            hidden.Add(component);
            component.enabled = false;
        }
    }

    void RestoreUI()
    {
        foreach (var component in hidden)
            if (component != null) component.enabled = true;
        hidden.Clear();
        ConfigManager.Allow_UI_Selection_Outside_UIBase = previousSelection;
    }

    void ReturnToTitle()
    {
        UniversalUI.EventSys.enabled = false;
        MenuMusic.RestoreGame();
        MenuController.on_press_back_to_menu = true;
        closing = true;
        water = null;
        menu = null;
        window = null;
        transition = SceneManager.LoadSceneAsync("Menu", new LoadSceneParameters(LoadSceneMode.Single));
    }

    void RequestClose()
    {
        if (Preflight) { MenuWindow.Quit(); return; }
        if (window == null || !window.ConfirmExit()) Close();
    }

    void Show()
    {
        if (Open || blackout == null || SceneManager.GetActiveScene().name != "Menu") return;
        blackout.color = Color.black;
        blackout.gameObject.SetActive(true);
        loadAfterFrame = Time.frameCount;
    }

    void LoadMenu()
    {
        previousSelection = ConfigManager.Allow_UI_Selection_Outside_UIBase;
        try
        {
            if (bundle == null) bundle = Bundle.LoadFromMemory(Resource("hamh.menu"));
            if (bundle == null) return;

            // GLOBAL CONTROL and its dimmer survive single-scene loads.
            var popup = PopupControl.Instance;
            if (popup != null)
            {
                HideCanvas(popup.gameObject);
                HideCanvas(popup.black_background);
            }
            transition = SceneManager.LoadSceneAsync(Preflight ? "PreflightInstalls" : "ModMenu", new LoadSceneParameters(LoadSceneMode.Single));
            if (transition == null) return;
            MenuMusic.SilenceGame();
            var friends = FriendServerConnector.Instance;
            if (friends != null && friends.friend_server_connection != null) friends.Disconnect();
            var audio = AudioControl.Instance;
            if (audio != null)
            {
                audio.StopAllMusic();
                audio.music = "";
            }
        }
        catch (Exception e) { HAMHMod.Logger.LogWarning($"[ModMenu] Load: {e}"); }
        finally
        {
            if (transition == null)
            {
                RestoreUI();
                if (Preflight)
                {
                    Preflight = false;
                    AudioListener.pause = false;
                    AttachLauncher();
                }
            }
        }
    }

    void Close()
    {
        if (menu == null || closing || transition != null) return;
        window?.CancelChecks();
        window = null;
        closing = true;
        holdBlack = false;
        blackout.gameObject.SetActive(true);
    }
}
