using System.Reflection;
using System.Runtime.Loader;

namespace HAModHelper.GamePlugin.Core.Debug;

/// <summary>
/// Loads assemblies bundled inside this plugin as embedded resources (currently
/// UniverseLib) so users don't have to drop extra DLLs into the plugins folder.
/// When the runtime can't find a referenced assembly on disk, our
/// AppDomain.AssemblyResolve handler pulls it from
/// "HAModHelper.GamePlugin.Resources.&lt;simpleName&gt;.dll" and loads it into
/// THIS plugin's load context.
///
/// That last part is the whole point: a bundled dep MUST share our load context
/// so its references to the Il2CppInterop assemblies resolve to the *same* Type
/// instances we (and the game) use. Loading it into a fresh, isolated
/// AssemblyLoadContext — as this used to — gives it duplicate interop types, and
/// reflection like UniverseLib's ReflectionUtility.GetTypeByName over
/// UnityEngine.InputSystem.* then comes back wrong and detonates on init.
/// </summary>
internal static class AssemblyManager
{
    // The context this plugin itself lives in. Embedded deps load here so they
    // see the identical interop types this plugin references.
    private static readonly AssemblyLoadContext OurContext =
        AssemblyLoadContext.GetLoadContext(Assembly.GetExecutingAssembly())
        ?? AssemblyLoadContext.Default;

    // Cache so a re-entrant resolve doesn't load the same dll twice (two copies
    // in the context = the same type-identity mess we're avoiding).
    private static readonly Dictionary<string, Assembly> _loaded = new();
    private static readonly object _gate = new();

    public static Assembly? AssemblyResolveEventListener(object? sender, ResolveEventArgs args)
    {
        if (string.IsNullOrEmpty(args?.Name))
            return null;

        // Robustly take the simple name ("UniverseLib.BIE.IL2CPP.Interop") out
        // of the full display name ("…, Version=…, Culture=…").
        var simpleName = new AssemblyName(args.Name).Name;
        if (string.IsNullOrEmpty(simpleName))
            return null;

        lock (_gate)
        {
            if (_loaded.TryGetValue(simpleName, out var already))
                return already;

            var resourceName = $"HAModHelper.GamePlugin.Resources.{simpleName}.dll";
            using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (stream is null)
                return null; // not one of ours — let other resolvers try

            var asm = OurContext.LoadFromStream(stream);
            _loaded[simpleName] = asm;
            return asm;
        }
    }

    /// <summary>
    /// Hooks the embedded-resource resolver. (Previously tried to splice itself
    /// to the front of a non-existent static AssemblyLoadContext.AssemblyResolve
    /// field via reflection and silently no-op'd — that event lives on AppDomain.
    /// A plain subscription is enough: the handler returns null for anything it
    /// doesn't own, so its position in the chain is irrelevant.)
    /// </summary>
    public static void SetOurResolveHandlerAtFront()
    {
        AppDomain.CurrentDomain.AssemblyResolve += AssemblyResolveEventListener;
    }
}
