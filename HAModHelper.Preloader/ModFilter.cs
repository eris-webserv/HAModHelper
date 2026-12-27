using BepInEx;
using BepInEx.Preloader.Core.Patching;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using HAModHelper.GamePlugin.Menu.Systems;

namespace HAModHelper.Preloader;

[PatcherPluginInfo("HAModHelper.ModFilter", "HAModHelper Mod Filter", "1.0.0")]
public sealed class ModFilter : BasePatcher
{
    public override void Initialize()
    {
        var discover = AccessTools.Method(typeof(IL2CPPChainloader), "DiscoverPlugins");
        new Harmony(Info.GUID).Patch(discover, postfix: new HarmonyMethod(typeof(ModFilter), nameof(Filter)));
    }

    static void Filter(ref IList<PluginInfo> __result)
    {
        var disabled = MenuSettings.Load().Disabled;
        disabled.Remove("HAModHelper.GamePlugin");
        var skipped = __result.Where(p => disabled.Contains(p.Metadata.GUID)).ToArray();
        AppContext.SetData("HAMH.DisabledPlugins", skipped);
        __result = __result.Except(skipped).ToList();
    }
}
