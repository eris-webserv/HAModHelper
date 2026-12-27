#nullable enable
using System.Text.Json;
using BepInEx;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed record MenuSettings
{
    static readonly string FileName = Path.Combine(Paths.ConfigPath, "hamh.json");
    static MenuSettings? current;
    internal static MenuSettings Current => current ??= Load();
    public string? FriendServer { get; init; }
    public bool Music { get; init; } = true;
    public HashSet<string> Disabled { get; init; } = new();
    public Dictionary<string, Dictionary<string, JsonElement>> ModConfig { get; init; } = new();

    internal static MenuSettings Load()
    {
        if (File.Exists(FileName))
            return JsonSerializer.Deserialize<MenuSettings>(File.ReadAllText(FileName))
                ?? throw new InvalidDataException("Invalid hamh.json");
        var old = Path.Combine(Paths.ConfigPath, "hamh.disabled");
        return File.Exists(old) ? new() { Disabled = File.ReadAllLines(old).ToHashSet() } : new();
    }

    internal void Save()
    {
        string temp = FileName + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this));
        File.Move(temp, FileName, true);
        current = this;
    }
}
