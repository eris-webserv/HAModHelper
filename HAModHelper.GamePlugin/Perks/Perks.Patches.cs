using HAModHelper.GamePlugin.Core.Events;
using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Perks.Events;
using HarmonyLib;
using HAModHelper.GamePlugin.Perks.Systems;

namespace HAModHelper.GamePlugin.Perks;

[HarmonyPatch(typeof(PerkControl), nameof(PerkControl.Start_0))]
internal static class PerkCachePatch
{
    static void Postfix() => PerkManager.Instance.ProcessQueuedPerks();
}

/// <summary>
/// Fires <see cref="PerkCastEvent"/> when the player uses a perk via its cast
/// button. PerkControl.PressPerkCastButton(index) casts the perk equipped in
/// slot A (index 0) or slot B (otherwise); we read the same
/// perk_slot_A/perk_slot_B field it does so the event carries the perk id the
/// game uses (e.g. "perk_giant", or a mod's "mod:perkname").
/// <para/>
/// This fires on the cast-button press — the player's intent to use the perk.
/// Casts the original then rejects (insufficient mana, disabled-on-server) still
/// fire here; that's the intended "attempted to use" semantics. Hook the
/// concrete cast methods instead if you need confirmed-cast-only.
/// </summary>
[HarmonyPatch(typeof(PerkControl), nameof(PerkControl.PressPerkCastButton))]
internal static class PerkCastEventPatch
{
    static void Postfix(PerkControl __instance, int index)
    {
        try
        {
            var perkId = index == 0 ? __instance.perk_slot_A : __instance.perk_slot_B;
            if (!string.IsNullOrEmpty(perkId))
                EventBus.Instance.Fire(new PerkCastEvent(perkId));
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-PERK] PerkCastEvent hook failed: {e}");
        }
    }
}
