using HAModHelper.GamePlugin.Core.Events;
using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Entities.Events;
using HAModHelper.GamePlugin.Entities.Systems;
using HarmonyLib;
using UnityEngine;

namespace HAModHelper.GamePlugin.Entities;

/// <summary>
/// Fires <see cref="EntityKilledEvent"/> when a Combatant dies. Combatant.Die
/// guards on is_dead and only does work on the killing blow, so we capture the
/// pre-call is_dead state and fire only when this call actually transitioned the
/// entity to dead (avoids double-fires from repeated Die calls).
/// </summary>
[HarmonyPatch(typeof(Combatant), nameof(Combatant.Die))]
internal static class CombatantDiePatch
{
    static void Prefix(Combatant __instance, out bool __state)
        => __state = __instance.is_dead;

    // __0 is the first argument (GameObject killa) — taken positionally so we
    // don't depend on the interop preserving the parameter name.
    static void Postfix(Combatant __instance, GameObject __0, bool __state)
    {
        if (__state) return; // already dead before this call — not a real death

        try
        {
            var entity = new Entity(__instance.gameObject, __instance);
            EventBus.Instance.Fire(new EntityKilledEvent(entity, __0));
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-ENT] Combatant.Die hook failed: {e}");
        }
    }
}

/// <summary>
/// Fires <see cref="EntityDespawnedEvent"/> when a Combatant's GameObject is
/// destroyed — distance deload or post-death cleanup.
/// </summary>
[HarmonyPatch(typeof(Combatant), nameof(Combatant.OnDestroy))]
internal static class CombatantOnDestroyPatch
{
    static void Postfix(Combatant __instance)
    {
        try
        {
            var entity = new Entity(__instance.gameObject, __instance);
            EventBus.Instance.Fire(new EntityDespawnedEvent(entity));
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-ENT] Combatant.OnDestroy hook failed: {e}");
        }
    }
}
