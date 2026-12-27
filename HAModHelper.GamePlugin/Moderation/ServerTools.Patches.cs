using HAModHelper.GamePlugin.Networking.Systems;
using HarmonyLib;
using UnityEngine;

namespace HAModHelper.GamePlugin.Moderation;

[HarmonyPatch]
internal static class ClaimChecks
{
    // Vanilla normally skips both checks for every moderator.
    static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(LandClaimControl), nameof(LandClaimControl.AllowedToBuild));
        yield return AccessTools.Method(typeof(LandClaimControl), nameof(LandClaimControl.IsFarEnoughAwayFromEnemyLandClaims));
    }

    static void Prefix(out bool __state)
    {
        var network = NetworkManager.Instance;
        var game = GameServerConnector.Instance;
        __state = network.IsServerModerator && !network.BypassClaims && game != null && game.is_moderator;
        if (__state) game!.is_moderator = false;
    }

    static void Finalizer(bool __state)
    {
        if (__state && GameServerConnector.Instance != null) GameServerConnector.Instance.is_moderator = true;
    }
}

[HarmonyPatch(typeof(LandClaimControl), nameof(LandClaimControl.IsCurrLandClaimMine))]
internal static class ClaimPermissions
{
    static void Postfix(LandClaimControl __instance, ref bool __result)
    {
        var network = NetworkManager.Instance;
        var game = GameServerConnector.Instance;
        if (game == null || !game.FullyInGame() || game.is_host) return;

        var user = PlayerData.Instance.GetGlobalString("username_lower");
        __result = (network.IsServerModerator && network.BypassClaims) ||
            (!string.IsNullOrEmpty(user) && string.Equals(__instance.curr_land_claim_player_0,
                user, StringComparison.OrdinalIgnoreCase));
    }
}

[HarmonyPatch(typeof(CombatControl), nameof(CombatControl.HitAllowed))]
internal static class PersonalPvp
{
    static void Prefix(GameObject attacker, out bool __state)
    {
        var game = GameServerConnector.Instance;
        __state = NetworkManager.Instance.PersonalPvp && game != null && !game.pvp_enabled &&
            GameController.Instance != null && attacker != null && attacker == GameController.Instance.player;
        if (__state) game!.pvp_enabled = true;
    }

    static void Finalizer(bool __state)
    {
        if (__state && GameServerConnector.Instance != null) GameServerConnector.Instance.pvp_enabled = false;
    }
}
