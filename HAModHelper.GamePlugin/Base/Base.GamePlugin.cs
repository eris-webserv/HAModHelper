using System.Diagnostics;
using HAModHelper.GamePlugin.Items.Systems;
using HAModHelper.GamePlugin.Menu.Systems;
using HAModHelper.GamePlugin.Networking.Systems;
using HAModHelper.GamePlugin.Perks.Systems;
using HAModHelper.GamePlugin.Entities.Systems;
using HAModHelper.GamePlugin.Core.Debug;
using BepInEx.Unity.IL2CPP;
using BepInEx;
using HarmonyLib;
using HAModHelper.GamePlugin.Gui.Systems;
using HAModHelper.GamePlugin.Dialogue.Systems;
using BepInEx.Logging;
using System.Reflection;
using System.Security.Cryptography;
using static FriendServerInterface;
using Il2CppSystem.IO;
using UniverseLib;
using UniverseLib.Config;

namespace HAModHelper.GamePlugin.Core;

public enum ModSide { Client, Both }

public readonly record struct ModInfo(
    string Name,
    string Description = "",
    UnityEngine.Sprite? Icon = null,
    ModSide Side = ModSide.Client);

public class ModData
{
    public string ModID { get; }
    public string ModName { get; }
    public string ModHash { get; }
    public PluginInfo Plugin { get; }
    public ModInfo? Info { get; internal init; }
    public ModSide Side => Info?.Side ?? ModSide.Client;

    public ModData(string modId, string modName, string modHash, PluginInfo plugin)
    {
        ModID = modId;
        ModName = modName;
        ModHash = modHash;
        Plugin = plugin;
    }
}

[BepInAutoPlugin]
public partial class HAMHMod : BasePlugin
{
    internal static BepInPlugin? PluginData;
    internal Harmony? Harmony { get; } = new(Id);
    internal static ManualLogSource Logger { private set; get; } = null!;
    internal static readonly string AssemblyHash = ComputeHash();

    /// <summary>
    /// Build channel, reported to servers inside MOD_HELLO's helper_version.
    /// Debug builds advertise "debug" so a Normal (non-anarchy) HAMP server can
    /// refuse them; Release builds advertise "release". Resolved from the DEBUG
    /// compile constant, so it cannot be flipped at runtime or via config.
    /// </summary>
    internal const string BuildType =
#if DEBUG
        "debug";
#else
        "release";
#endif

    internal static string HelperVersion => $"{BuildType}:{Version}@{AssemblyHash}";

    public static List<ModData> LoadedMods { get; private set; } = new();

    static HAMHMod()
    {
        AssemblyManager.SetOurResolveHandlerAtFront();
    }

    static string ComputeHash()
    {
        var path = Assembly.GetExecutingAssembly().Location;
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(System.IO.File.ReadAllBytes(path));
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }

    public List<ModData> BuildModList()
    {
        var mods = new List<ModData>();
        foreach (var (guid, info) in IL2CPPChainloader.Instance.Plugins)
        {
            if (guid == HAMHMod.Id) continue;
            mods.Add(CreateModData(info));
        }
        return mods;
    }

    private ModData CreateModData(PluginInfo info)
    {
        var hash = HashAssembly(info.Location);
        var metadata = GetModInfo(info.Instance);
        return new ModData($"{info.Metadata.GUID}@{hash}", metadata?.Name ?? info.Metadata.Name, hash, info)
        {
            Info = metadata
        };
    }

    private static ModInfo? GetModInfo(object? plugin)
    {
        try
        {
            var method = plugin?.GetType().GetMethod("GetModInfo", Type.EmptyTypes);
            if (method?.ReturnType == typeof(ModInfo) && method.Invoke(plugin, null) is ModInfo info
                && !string.IsNullOrWhiteSpace(info.Name) && Enum.IsDefined(info.Side))
                return info;
        }
        catch (Exception) { }
        return null;
    }

    private void PrepareMods()
    {
        LoadedMods = BuildModList();
        foreach (var mod in LoadedMods)
        {
            if (mod.Info == null) continue;
            MainThreadDispatcher.Enqueue(() =>
            {
                var plugin = mod.Plugin.Instance;
                plugin.GetType().GetMethod("InitMod", Type.EmptyTypes)?.Invoke(plugin, null);
            });
        }
    }

    private string HashAssembly(string? path)
    {
        if (string.IsNullOrEmpty(path)) return "unknown";
        string hash;
        try
        {
            using var sha = SHA256.Create();
            hash = Convert.ToHexString(sha.ComputeHash(System.IO.File.ReadAllBytes(path))).ToLowerInvariant();
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogWarning($"[HAMH] Couldn't hash {path}: {e.Message}");
            hash = "unknown";
        }
        return hash;
    }

    public override void Load()
    {
        Logger = base.Log;
        // Wire the BepInEx-free logging indirection (see HAMHLog).
        HAMHLog.InfoSink  = m => Logger.LogInfo(m);
        HAMHLog.WarnSink  = m => Logger.LogWarning(m);
        HAMHLog.ErrorSink = m => Logger.LogError(m);
        PluginData = MetadataHelper.GetMetadata(this);

        if (Harmony is null)
        {
            Log.LogError("[HAMH] WHERE THE FUCK IS HARMONY?!?!?!? (Harmony didn't load. The mod will crash once it gets to hooking required functions.)");
        }

        Log.LogInfo($"[HAMH] Starting initialization with mod version {Version}, hash {AssemblyHash}");

#if DEBUG
        Log.LogWarning($"[HAMH] You are using a Debug build of this plugin! Certain features may be inconsistent with the Release version.");
#endif

        MenuManager.Instance.Preflight = PreloaderInstaller.Install();
        if (MenuManager.Instance.Preflight) UnityEngine.AudioListener.pause = true;
        AddComponent<MainThreadDispatcher>();

        Log.LogInfo("[HAMH] Initializing subsystems...");
        try
        {
            void Init(string name, Action initialize)
            {
                var timer = Stopwatch.StartNew();
                initialize();
                Log.LogInfo($"[HAMH] Initialized {name} in {timer.ElapsedMilliseconds}ms.");
            }

            Init(nameof(ItemManager), ItemManager.Instance.Initialize);
            Init(nameof(PerkManager), PerkManager.Instance.Initialize);
            Init(nameof(WorldPrefabManager), WorldPrefabManager.Instance.Initialize);
            Init(nameof(CraftingInjectionManager), CraftingInjectionManager.Instance.Initialize);
            Init(nameof(NetworkManager), NetworkManager.Instance.Initialize);
            Init(nameof(EntityManager), EntityManager.Instance.Initialize);
            Init(nameof(WindowManager), WindowManager.Instance.Initialize);
            Init(nameof(DialogueManager), DialogueManager.Instance.Initialize);
            Init("UniverseLib", () => Universe.Init(1f, OnUniverseInited,
                (msg, _) => Log.LogInfo(msg), new UniverseLibConfig { Disable_EventSystem_Override = true }));
        }
        catch (Exception ex)
        {
            Log.LogError("[HAMH] Something went terribly wrong during subsystems initialization, please contact the developer! Below is the thrown exception:");

            Log.LogError(ex);
        }

        Log.LogInfo("[HAMH] Applying Harmony patches...");
        try
        {
            Harmony!.PatchAll();
        }
        catch (Exception ex)
        {
            Log.LogError("[HAMH] Failed to apply Harmony patches, please contact the developer! Below is the thrown exception:");

            Log.LogError(ex);
        }
        var patches = Harmony!.GetPatchedMethods();
        if (patches.Count() == 1)
        {
            Log.LogError("[HAMH] Failed to apply Harmony patches, please contact the developer with your log.");
        }
        Log.LogInfo($"[HAMH] Applied {patches.Count()} Harmony patches.");

        // Debug init
#if DEBUG
        Log.LogInfo("[HAMH-DBG] Running DebugHelper (use Release plugin to disable this!)");
        DebugHelper.Instance.Initialize();
#endif

        if (!MenuManager.Instance.Preflight) MainThreadDispatcher.Enqueue(PrepareMods);
        Log.LogInfo("[HAMH] Initialization complete.");
    }

    private static void OnUniverseInited()
    {
#if DEBUG
        Logger.LogInfo("[HAMH-DBG] UniverseLib ready, creating debug UI.");
        DebugHelper.Instance.InitializeUI();
#endif
        MenuManager.Instance.Initialize();
    }

    private static void DebugLog(string toLog)
    {
#if DEBUG
        Logger.LogDebug(toLog);
#endif
    }

    // Restore the left/right miniwindow tabs when the friends list (screen 4) is opened.
    // The current game calls HideMiniwindowHeaders for screen 4, hiding the tab that lets
    // you swap to the public server browser. This postfix re-shows them after the setup runs.
    [HarmonyPatch(typeof(FriendServerInterface), "ChangeFriendScreen", new Type[] { typeof(friend_window_screen) })]
    private static class RestoreServerListTabPatch
    {
        static void Postfix(friend_window_screen new_screen)
        {
            if (new_screen != friend_window_screen.friend_list) return;
            var wc = WindowControl.Instance;
            if (wc == null) return;
            wc.ShowMiniwindowHeaders();
            var wpc = WindowPrefabsControl.Instance;
            if (wpc == null) return;

            var windowPrefabScreen = wpc.prefab_screens_instantiated["FRIENDS-friends_list"];
            var header = windowPrefabScreen.transform.Find("header");
            if (header != null)
                header.gameObject.SetActive(false);
        }
    }

    [HarmonyPatch(typeof(AdvertControl), nameof(AdvertControl.LaunchAds))]
    public static class IHateAds
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(PopupControl), "ShowRewardAskPopup", new Type[] { typeof(AdvertControl.reward_ad_type) })]

    private static class IReallyHateAds
    {
        static bool Prefix(AdvertControl.reward_ad_type reward_ad_type_t)
        {
            DebugLog("Blocked an ad");
            return false;
        }
    }

    [HarmonyPatch(typeof(ResourceControl), "TryLoadInventoryItem", new Type[] { typeof(string) })]
    private static class TryLoadInventoryItemPatch
    {
        [HarmonyPrefix]
        static bool Prefix(string item_name, ref bool __result)
        {
            DebugLog($"[HAMH] TryLoadInventoryItem called for item: {item_name}");

            var mgr = ItemManager.Instance;

            mgr.ProcessQueuedItems();

            var isBaseItem = mgr.IsBaseItem(item_name);

            if (isBaseItem)
            {
                if (mgr.IsBaseItemBlocked(item_name))
                {
                    DebugLog($"[HAMH] Blocking base game item {item_name}");
                    __result = false;
                    return false;
                }
                else
                {
                    DebugLog($"[HAMH] Ignoring base game item {item_name}");
                    return true; // Let the game handle the rest from here...
                }
            }

            var item = mgr.GetItem(item_name);
            if (item != null)
            {
                DebugLog($"[HAMH] Providing modded item for {item_name}");
                mgr.TryInjectIntoGameCache(item_name, item);
                __result = true;
                return false;
            }

            DebugLog($"[HAMH] No item found for {item_name}");
            return true; // Let the game handle the rest from here...
        }
    }

    [HarmonyPatch(typeof(inventory_ctr), "GetFullItemName", new Type[] { typeof(InventoryItem) })]
    private static class GetFullItemNamePatch
    {
        [HarmonyPrefix]
        static bool Prefix(InventoryItem item, ref string __result)
        {
            DebugLog("[HAMH] GetFullItemName called for item: " + item.item_name);

            var mgr = ItemManager.Instance;

            var modItem = mgr.GetItem(item.item_name);

            if (modItem != null)
            {
                DebugLog($"[HAMH] Returning modded name for {item.item_name}: {modItem.Name}");
                __result = modItem.Name;
                return false;
            }

            DebugLog($"[HAMH] No modded item found for {item.item_name}");

            return true; // Let the game handle the rest from here...
        }
    }

}

