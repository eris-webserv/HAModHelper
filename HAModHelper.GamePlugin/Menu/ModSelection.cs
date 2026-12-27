using BepInEx;
using BepInEx.Unity.IL2CPP;
using HAModHelper.GamePlugin.Core;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed class ModSelection
{
    HashSet<string> Saved => MenuSettings.Current.Disabled;
    readonly HashSet<string> pending = new();
    readonly PluginInfo[]? skipped = AppContext.GetData("HAMH.DisabledPlugins") as PluginInfo[];

    internal readonly PluginInfo[] Plugins;
    internal bool Available => skipped != null;
    internal int Changes => pending.Count;
    internal bool Changed(string id) => pending.Contains(id);
    internal bool Enabled(string id) => Saved.Contains(id) == Changed(id);

    internal ModSelection()
    {
        Plugins = IL2CPPChainloader.Instance.Plugins.Values.Concat(skipped ?? [])
            .Where(p => p.Metadata.GUID != HAMHMod.Id)
            .DistinctBy(p => p.Metadata.GUID)
            .OrderBy(p => p.Metadata.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal ModData? Find(string id) => HAMHMod.LoadedMods.FirstOrDefault(m => m.Plugin.Metadata.GUID == id);

    internal void Toggle(string id)
    {
        if (!pending.Add(id)) pending.Remove(id);
    }

    internal void Undo() => pending.Clear();

    internal HashSet<string> Validate()
    {
        if (Changes == 0) return Saved;
        if (!Available) throw new InvalidOperationException("Install the HAModHelper preloader first.");
        var next = new HashSet<string>(Saved);
        next.SymmetricExceptWith(pending);
        foreach (var plugin in Plugins.Where(p => Enabled(p.Metadata.GUID)))
            foreach (var dep in plugin.Dependencies)
                if (dep.Flags.HasFlag(BepInDependency.DependencyFlags.HardDependency) && next.Contains(dep.DependencyGUID))
                    throw new InvalidOperationException($"{plugin.Metadata.Name} requires {dep.DependencyGUID}.");

        return next;
    }
}
