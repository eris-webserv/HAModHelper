using HarmonyLib;

namespace HAModHelper.GamePlugin.Core.Debug;

#if DEBUG
/// <summary>
/// Restores the game's own developer interface (the "dev - top left" and
/// "dev - bottom center" screens that drive <see cref="DevBuildControl"/>).
/// <para/>
/// Nothing about that UI is stripped from the shipped build — the prefabs and
/// all of DevBuildControl's backend are present. It is gated on a single field,
/// <c>GameplayGUIControl.curr_GUI</c> (<c>GUI_layout_t</c>:
/// <c>standard_gameplay</c> / <c>dev_interface</c>):
/// <list type="bullet">
/// <item><c>ShowGameplayGui()</c> creates both dev screens when curr_GUI is
/// dev_interface, and <b>destroys</b> them when it is standard_gameplay.</item>
/// <item><c>HideGameplayGui()</c> destroys them unconditionally — it never
/// reads curr_GUI.</item>
/// </list>
/// That pairing is self-healing on its own (hide destroys, show re-creates), so
/// the only thing actually needed is to stop curr_GUI being reset out from
/// under us. It gets reset by <c>ConsoleControl.OnPressSubmit</c> and, notably,
/// by <c>GameServerReceiver.OnReceive</c> on certain packets — which is why the
/// vanilla <c>dev</c> console command appears to work and then silently stops.
/// <para/>
/// So we do NOT re-create the screens in a HideGameplayGui postfix: hiding them
/// while a window is open is the intended behaviour, and forcing them back
/// would float the dev bar over the inventory. We only pin curr_GUI.
/// </summary>
internal static class DevMode
{
    /// <summary>
    /// Whether the dev interface is being held open. Read by
    /// <see cref="DevModeShowGuiPatch"/> on every ShowGameplayGui call.
    /// </summary>
    internal static bool Enabled { get; private set; }

    const string DevModeGlobalKey = "dev_mode";

    /// <summary>
    /// Flips the dev interface on or off and applies it immediately. Also
    /// mirrors the state into the game's own persisted <c>dev_mode</c> global,
    /// which is what <c>BreedControl.Start_1</c> reads to pick the layout on a
    /// fresh scene — same thing the vanilla <c>dev</c> console command sets.
    /// </summary>
    internal static void Toggle() => Set(!Enabled);

    internal static void Set(bool enabled)
    {
        Enabled = enabled;

        var gui = GameplayGUIControl.Instance;
        if (gui == null)
        {
            // Pre-scene: the pinning patch will apply it on the first
            // ShowGameplayGui once a world is actually loaded.
            HAMHLog.Info($"[HAMH-DBG] Dev mode {(enabled ? "enabled" : "disabled")} " +
                         "(no GameplayGUIControl yet — applies on world load)");
            return;
        }

        gui.curr_GUI = enabled
            ? GameplayGUIControl.GUI_layout_t.dev_interface
            : GameplayGUIControl.GUI_layout_t.standard_gameplay;

        // Re-runs the create/destroy branch for the two dev screens.
        gui.ShowGameplayGui();

        var playerData = PlayerData.Instance;
        if (playerData != null)
            playerData.SetGlobalShort(DevModeGlobalKey, (short)(enabled ? 1 : 0));

        HAMHLog.Info($"[HAMH-DBG] Dev mode {(enabled ? "enabled" : "disabled")}");
    }
}

/// <summary>
/// Pins <c>curr_GUI</c> to dev_interface while <see cref="DevMode.Enabled"/> is
/// set, so ShowGameplayGui always takes its create branch instead of the branch
/// that destroys the dev screens.
/// </summary>
[HarmonyPatch(typeof(GameplayGUIControl), nameof(GameplayGUIControl.ShowGameplayGui))]
internal static class DevModeShowGuiPatch
{
    static void Prefix(GameplayGUIControl __instance)
    {
        try
        {
            if (!DevMode.Enabled) return;
            __instance.curr_GUI = GameplayGUIControl.GUI_layout_t.dev_interface;
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-DBG] Dev mode GUI pin failed: {e}");
        }
    }
}
#endif
