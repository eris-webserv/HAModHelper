using System.Text.Json;
using HAModHelper.GamePlugin.Configuration;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed partial class MenuWindow
{
    readonly Dictionary<(ModConfig Config, ConfigOption Option), object> edits = new();

    void Stage(ModConfig config, ConfigOption option, object value)
    {
        if (value.Equals(config.Values[option.Id])) edits.Remove((config, option));
        else edits[(config, option)] = value;
        UpdateFooter();
    }

    Dictionary<string, Dictionary<string, JsonElement>> ConfigSnapshot()
    {
        var saved = MenuSettings.Current.ModConfig;
        if (edits.Count == 0) return saved;
        var next = new Dictionary<string, Dictionary<string, JsonElement>>(saved);
        foreach (var group in edits.GroupBy(edit => edit.Key.Config.Mod.Plugin.Metadata.GUID))
        {
            var values = new Dictionary<string, JsonElement>(saved.GetValueOrDefault(group.Key) ?? new());
            foreach (var (key, value) in group)
                values[key.Option.Id] = JsonSerializer.SerializeToElement(value);
            next[group.Key] = values;
        }
        return next;
    }

    void PublishConfig()
    {
        foreach (var (key, value) in edits)
            key.Config.Values[key.Option.Id] = value;
        foreach (var group in edits.Keys.GroupBy(key => key.Config))
            group.Key.Notify(group.Select(key => key.Option.Id).ToArray());
        edits.Clear();
    }

    ModConfig? selectedConfig;
    float listOffset;

    void DrawModConfig()
    {
        if (selectedConfig == null)
        {
            var configs = ConfigManager.Instance.Registered.Values
                .OrderBy(c => c.Mod.ModName, StringComparer.OrdinalIgnoreCase).ToArray();
            Label(body, "Mod Config", 14, 0, 480, 52, 25);
            if (configs.Length == 0)
                Label(body, "No installed mods have registered settings.", 14, 60, 700, 40, 20, Muted);
            var list = ScrollList(configs.Length * 71, listOffset);
            int y = 4;
            foreach (var entry in configs)
            {
                var open = Button(list.gameObject, entry.Mod.ModName, 14, y, 688, 56, Accent, () =>
                {
                    listOffset = list.anchoredPosition.y;
                    selectedConfig = entry;
                    Draw();
                });
                open.ButtonText.supportRichText = false;
                open.ButtonText.text = entry.Mod.ModName;
                open.ButtonText.resizeTextForBestFit = true;
                open.ButtonText.resizeTextMinSize = 14;
                open.ButtonText.resizeTextMaxSize = 23;
                y += 71;
            }
            return;
        }

        var config = selectedConfig;
        Button(body, "Back", 0, 2, 110, 45, Accent, () =>
        {
            selectedConfig = null;
            Draw();
        });
        Label(body, config.Mod.ModName, 128, 0, 580, 52, 25).supportRichText = false;
        var options = config.Options;
        var content = ScrollList(options.Length * 100);
        for (int i = 0; i < options.Length; i++)
        {
            var option = options[i];
            var row = Box(content.gameObject, option.Id, 0, 5 + i * 100, 714, 90, Color.clear);
            if (i > 0) Box(row, "Divider", 14, -5, 688, 1, new Color(.55f, .8f, 1f, .2f));
            var value = edits.GetValueOrDefault((config, option), config.Values[option.Id]);
            Label(row, option.Label, 16, option.RestartRequired ? 6 : 23, 300, 44, 21);
            if (option.RestartRequired) Label(row, "Restart required", 16, 46, 300, 32, 17, Muted);
            switch (option)
            {
                case ToggleOption:
                    bool on = (bool)value;
                    UniverseLib.UI.Models.ButtonRef toggle = null!;
                    toggle = Button(row, on ? "On" : "Off", 542, 18, 168, 54, on ? green : Accent, () =>
                    {
                        on = !on;
                        Stage(config, option, on);
                        SetToggle(toggle, on ? "ON" : "OFF", on ? green : Accent);
                    });
                    break;
                case TextOption text:
                    var input = Field(row, option.Id, "", 324, 19, 384);
                    input.Component.characterLimit = text.MaxLength;
                    input.Text = (string)value;
                    input.OnValueChanged += v => { if (row != null) Stage(config, option, v); };
                    break;
                case SliderOption range:
                    var obj = UIFactory.CreateSlider(row, option.Id, out var slider);
                    Place(obj, 324, 21, 285, 48);
                    obj.transform.Find("Background").GetComponent<Image>().color = Ink;
                    slider.fillRect.GetComponent<Image>().color = Accent;
                    slider.handleRect.GetComponent<Image>().color = Color.white;
                    UniverseLib.RuntimeHelper.SetColorBlockAuto(slider, Color.white);
                    slider.minValue = range.Min;
                    slider.maxValue = range.Max;
                    slider.value = (float)value;
                    var number = Label(row, slider.value.ToString("0.##"), 622, 19, 90, 52, 20);
                    slider.onValueChanged.AddListener((Action<float>)(v =>
                    {
                        number.text = v.ToString("0.##");
                        Stage(config, option, v);
                    }));
                    break;
            }
        }
    }
}
