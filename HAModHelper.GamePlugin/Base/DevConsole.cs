namespace HAModHelper.GamePlugin.Core.Debug;

#if DEBUG
/// <summary>
/// The game's own developer console (<see cref="ConsoleControl"/>), which ships
/// intact in the retail build — prefab, input field, command history, log
/// overlay and all ~40 commands. Nothing gates it but the UI button that calls
/// PressConsoleButton, which only flips console_parent_obj active.
/// </summary>
internal static class DevConsole
{
    internal static void Toggle()
    {
        var console = ConsoleControl.Instance;
        if (console == null)
        {
            HAMHLog.Info("[HAMH-DBG] No ConsoleControl in this scene");
            return;
        }
        console.PressConsoleButton();
    }
}
#endif
