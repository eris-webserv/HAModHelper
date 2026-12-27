using HarmonyLib;

namespace HAModHelper.GamePlugin.Market;

[HarmonyPatch(typeof(ShopControl))]
internal static class MarketPatches
{
    [HarmonyPrefix, HarmonyPatch(nameof(ShopControl.TryOpenShop))]
    static void Open(ShopControl __instance)
    {
        if (InAppPurchaseControl.Instance != null)
            __instance.SHOP_STATE = ShopControl.shop_state.load_GOOD;
    }

    [HarmonyPrefix, HarmonyPatch(nameof(ShopControl.ShopFailedLoading))]
    static bool LoadingFailed(ShopControl __instance) =>
        !__instance.is_shop_window_open || __instance.SHOP_STATE != ShopControl.shop_state.load_GOOD;
}
