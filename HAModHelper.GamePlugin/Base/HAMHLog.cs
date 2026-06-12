namespace HAModHelper.GamePlugin.Core;

/// <summary>
/// Logging indirection so manager/system code can log without a direct compile
/// reference to BepInEx types in its method bodies. The sinks are wired to the
/// BepInEx logger in <c>HAMHMod.Load()</c>; in unit tests they stay null and the
/// calls are no-ops. This matters because the .NET JIT resolves every type a
/// method references when it compiles it — a direct <c>ManualLogSource</c>
/// reference would force the test host to load BepInEx.Core (which isn't present
/// there) and throw before any DebugNoLoad short-circuit could run.
/// </summary>
public static class HAMHLog
{
    internal static Action<string>? InfoSink;
    internal static Action<string>? WarnSink;
    internal static Action<string>? ErrorSink;

    public static void Info(string message)  => InfoSink?.Invoke(message);
    public static void Warn(string message)  => WarnSink?.Invoke(message);
    public static void Error(string message) => ErrorSink?.Invoke(message);
}
