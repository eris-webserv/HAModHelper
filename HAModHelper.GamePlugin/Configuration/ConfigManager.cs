using System.Text.Json;
using BepInEx.Unity.IL2CPP;
using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Menu.Systems;

namespace HAModHelper.GamePlugin.Configuration;

public abstract record ConfigOption(string Id, string Label, bool RestartRequired);
public sealed record ToggleOption(string Id, string Label, bool Default, bool RestartRequired = false)
    : ConfigOption(Id, Label, RestartRequired);
public sealed record SliderOption(string Id, string Label, float Default, float Min, float Max, bool RestartRequired = false)
    : ConfigOption(Id, Label, RestartRequired);
public sealed record TextOption(string Id, string Label, string Default, int MaxLength = 128, bool RestartRequired = false)
    : ConfigOption(Id, Label, RestartRequired);

public sealed class ModConfig
{
    internal readonly ModData Mod;
    internal readonly ConfigOption[] Options;
    internal readonly Dictionary<string, object> Values = new();
    public event Action<IReadOnlyList<string>>? Changed;

    public T Get<T>(string id) => (T)Values[id];

    internal ModConfig(ModData mod, ConfigOption[] options)
    {
        Mod = mod;
        Options = options.ToArray();
        var saved = MenuSettings.Current.ModConfig.GetValueOrDefault(mod.Plugin.Metadata.GUID);
        foreach (var option in Options)
        {
            if (string.IsNullOrWhiteSpace(option.Id) || string.IsNullOrWhiteSpace(option.Label))
                throw new ArgumentException("Settings require an ID and label.");

            var value = saved?.GetValueOrDefault(option.Id) ?? default;
            object initial = option switch
            {
                ToggleOption t => value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : t.Default,
                SliderOption s when float.IsFinite(s.Min) && float.IsFinite(s.Max) && s.Min < s.Max
                    && s.Default >= s.Min && s.Default <= s.Max =>
                    value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float v) && float.IsFinite(v)
                        ? Math.Clamp(v, s.Min, s.Max) : s.Default,
                TextOption t when t.MaxLength > 0 && t.Default.Length <= t.MaxLength =>
                    value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.Length <= t.MaxLength
                        ? text : t.Default,
                _ => throw new ArgumentException($"Invalid setting: {option.Id}")
            };
            Values.Add(option.Id, initial);
        }
    }

    internal void Notify(string[] ids)
    {
        try { Changed?.Invoke(ids); }
        catch (Exception e) { HAMHLog.Error($"Config callback for {Mod.ModName}: {e}"); }
    }
}

public sealed class ConfigManager
{
    public static ConfigManager Instance { get; } = new();
    internal readonly Dictionary<string, ModConfig> Registered = new();
    private ConfigManager() { }

    public ModConfig Register(BasePlugin plugin, params ConfigOption[] defaults)
    {
        var mod = HAMHMod.LoadedMods.FirstOrDefault(m => ReferenceEquals(m.Plugin.Instance, plugin));
        if (mod?.Info == null) throw new InvalidOperationException("Register in InitMod after advertising GetModInfo.");
        if (defaults.Length == 0) throw new ArgumentException("Provide at least one setting.");
        var config = new ModConfig(mod, defaults);
        Registered.Add(mod.Plugin.Metadata.GUID, config);
        return config;
    }
}
