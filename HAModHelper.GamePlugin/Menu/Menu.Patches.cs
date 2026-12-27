using System.Reflection;
using HarmonyLib;
using UniverseLib.Input;
using HAModHelper.GamePlugin.Menu.Systems;

namespace HAModHelper.GamePlugin.Menu.Patches;

[HarmonyPatch(typeof(MenuController), nameof(MenuController.Start_0))]
internal static class TitleButtons
{
    static void Postfix() => MenuManager.Instance.AttachLauncher();
}

[HarmonyPatch]
internal static class MenuInput
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(GamepadInput), nameof(GamepadInput.GetMouseButton));
        yield return AccessTools.Method(typeof(GamepadInput), nameof(GamepadInput.GetMouseButtonDown));
        yield return AccessTools.Method(typeof(GamepadInput), nameof(GamepadInput.GetMouseButtonUp));
    }

    static void Postfix(ref bool __result)
    {
        if (__result && (MenuManager.Instance.Open || Moderation.ModeratorMenu.Open || PointerCapture.Active)) __result = false;
    }
}

