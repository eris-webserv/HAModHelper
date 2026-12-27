using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Core.Events;
using HAModHelper.GamePlugin.Gui.Events;
using HAModHelper.GamePlugin.Gui.Interfaces;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HAModHelper.GamePlugin.Gui.Systems;

/// <summary>
/// Lets mods register their own AssetBundle-backed UI screens and show/hide them under
/// the game's main GUI canvas. Registered screens are written into
/// <c>WindowPrefabsControl.prefab_screens_instantiated</c> so the game's own
/// <c>GetScreen</c>/<c>GetObject</c>/<c>DestroyScreen</c> calls keep working on them too —
/// mirrors how <see cref="Items.Systems.WorldPrefabManager"/> injects custom world prefabs.
/// </summary>
public sealed class WindowManager
{
    public static WindowManager Instance { get; } = new();

    private sealed class ScreenEntry
    {
        public required AssetBundle Bundle;
        public required string AssetName;
        public GameObject? Cache;
        public GameObject? Instance;
    }

    private readonly Dictionary<string, ScreenEntry> _screens = new();

    // TEST-ONLY: Spoof a fake WindowPrefabsControl for tests
    public IWindowPrefabsControl? DebugWindowPrefabsControlSource { get; set; }

    private WindowManager() { }

    private IWindowPrefabsControl? GetControl()
    {
        if (DebugWindowPrefabsControlSource?.GetType() == typeof(DebugNoLoadWindowPrefabsControl))
            return null;

        if (DebugWindowPrefabsControlSource != null)
            return DebugWindowPrefabsControlSource;

        try
        {
            var wpc = WindowPrefabsControl.Instance;
            var wc = WindowControl.Instance;
            if (wpc == null || wc == null) return null;
            var proxy = new UnityWindowPrefabsControl(wpc, wc);
            return proxy.GuiCanvasTransform == null ? null : proxy;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>TEST-ONLY: Reset system state.</summary>
    public void Reset()
    {
        _screens.Clear();
        DebugWindowPrefabsControlSource = null;
    }

    /// <summary>Initialize the window manager (called on game start).</summary>
    public void Initialize()
    {
    }

    /// <summary>
    /// Register a custom screen prefab.
    /// </summary>
    /// <param name="screenId">Unique id for the screen, used with <see cref="ShowScreen"/> etc.</param>
    /// <param name="bundle">AssetBundle that contains the prefab. Keep a static reference
    ///   in your plugin so the native backing is never freed.</param>
    /// <param name="assetName">Name of the prefab asset inside the bundle.</param>
    public void RegisterScreen(string screenId, AssetBundle bundle, string assetName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(screenId);
        ArgumentException.ThrowIfNullOrWhiteSpace(assetName);
        ArgumentNullException.ThrowIfNull(bundle);
        if (_screens.TryGetValue(screenId, out var previous) && previous.Instance != null)
            throw new InvalidOperationException("Destroy the existing screen before replacing it.");
        _screens[screenId] = new ScreenEntry { Bundle = bundle, AssetName = assetName };
    }

    /// <summary>
    /// Instantiate (first call) or re-show a registered custom screen, parented under the
    /// game's main GUI canvas. Returns null if the screen isn't registered or the game's
    /// window system isn't loaded yet.
    /// </summary>
    public GameObject? ShowScreen(string screenId)
    {
        if (!_screens.TryGetValue(screenId, out var entry)) return null;
        var control = GetControl();
        if (control == null) return null;
        if (control.HasScreen(screenId))
        {
            var existing = control.GetScreen(screenId);
            if (existing == null || existing != entry.Instance) return null;
            if (!existing.activeSelf)
            {
                existing.SetActive(true);
                EventBus.Instance.Fire(new CustomScreenOpenedEvent(screenId));
            }
            return existing;
        }

        if (entry.Cache == null)
        {
            var asset = entry.Bundle.LoadAsset(entry.AssetName);
            if (asset == null) return null;
            entry.Cache = asset.Cast<GameObject>();
        }

        var instance = Object.Instantiate(entry.Cache, control.GuiCanvasTransform);
        entry.Instance = instance;
        control.RegisterInstantiated(screenId, instance);
        instance.SetActive(true);

        EventBus.Instance.Fire(new CustomScreenOpenedEvent(screenId));
        return instance;
    }

    /// <summary>Hide a shown custom (or base-game) screen without destroying it.</summary>
    public bool HideScreen(string screenId)
    {
        var control = GetControl();
        if (control == null || !control.HasScreen(screenId)) return false;
        var existing = control.GetScreen(screenId);
        if (existing == null || !existing.activeSelf) return false;

        existing.SetActive(false);
        EventBus.Instance.Fire(new CustomScreenClosedEvent(screenId));
        return true;
    }

    /// <summary>Destroy a shown custom (or base-game) screen entirely.</summary>
    public bool DestroyScreen(string screenId)
    {
        var control = GetControl();
        if (control == null || !control.HasScreen(screenId)) return false;

        bool open = control.GetScreen(screenId)?.activeSelf == true;
        control.DestroyScreen(screenId);
        if (_screens.TryGetValue(screenId, out var entry)) entry.Instance = null;
        if (open) EventBus.Instance.Fire(new CustomScreenClosedEvent(screenId));
        return true;
    }

    /// <summary>Look up a child object inside a screen (custom or base-game) by name.</summary>
    public GameObject? GetObject(string screenId, string objName) => GetControl()?.GetObject(screenId, objName);
}
