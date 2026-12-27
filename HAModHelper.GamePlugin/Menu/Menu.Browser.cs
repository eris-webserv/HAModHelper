using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Systems;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed partial class MenuWindow
{
    static readonly Dictionary<string, RegistryMod> queue = new(StringComparer.OrdinalIgnoreCase);
    readonly List<Texture2D> registryIcons = new();
    RegistryMod[]? catalog;
    RegistryMod? browsing;
    bool showBrowser, showQueue;

    void DrawBrowser()
    {
        checks = new();
        var token = checks.Token;
        if (browsing != null)
        {
            DrawDetails(browsing, token);
            return;
        }

        if (showQueue)
        {
            Button(body, "Back", 0, 2, 110, 45, Accent, () => { showQueue = false; Draw(); });
            Label(body, $"Queue  /  {queue.Count}", 130, 0, 320, 52, 25);
            if (queue.Count > 0)
                Button(body, "Download all", 498, 2, 216, 45, green, DownloadAll);
        }
        else
        {
            Button(body, "Back", 0, 2, 110, 45, Accent, () => Select(0));
            Label(body, "Browse mods", 128, 0, 210, 52, 25);
            Button(body, $"Queue ({queue.Count})", 330, 2, 184, 45, green,
                () => { showQueue = true; Draw(); }).Component.interactable = queue.Count > 0;
            Button(body, "Refresh", 540, 2, 174, 45, Accent, () => { catalog = null; listOffset = 0; Draw(); });
        }

        if (!showQueue && catalog == null)
        {
            var message = Label(body, "Loading...", 14, 80, 680, 44, 22, Muted);
            _ = Task.Run(async () =>
            {
                try
                {
                    var results = await ModRegistry.List(token);
                    MainThreadDispatcher.Enqueue(() =>
                    {
                        if (token.IsCancellationRequested || message == null) return;
                        catalog = results;
                        Draw();
                    });
                }
                catch (Exception e)
                {
                    if (token.IsCancellationRequested) return;
                    HAMHLog.Warn($"[Registry] {e.Message}");
                    MainThreadDispatcher.Enqueue(() =>
                    {
                        if (!token.IsCancellationRequested && message != null) message.text = "Registry unavailable.";
                    });
                }
            }, token);
            return;
        }

        var entries = showQueue ? queue.Values.ToArray() : catalog!;
        if (entries.Length == 0)
        {
            Label(body, showQueue ? "Queue empty." : "No mods yet.", 14, 80, 680, 44, 22, Muted);
            return;
        }

        var list = ScrollList(entries.Length * 112, showQueue ? 0 : listOffset);
        var icons = new List<(RegistryMod Mod, RawImage Image)>();
        int y = 5;
        foreach (var mod in entries)
        {
            var row = Box(list.gameObject, mod.Id, 0, y, 714, 102, Ink);
            y += 112;
            var tile = Box(row, "Icon", 14, 17, 68, 68, new Color(.025f, .09f, .15f));
            var initial = Label(tile, mod.Name[..1], 0, 0, 68, 68, 30, Muted);
            initial.alignment = TextAnchor.MiddleCenter;
            if (mod.Icon)
            {
                var image = UIFactory.CreateUIObject("Image", tile).AddComponent<RawImage>();
                image.raycastTarget = false;
                image.enabled = false;
                icons.Add((mod, image));
            }
            Label(row, mod.Name, 98, 5, 444, 34, 23).supportRichText = false;
            var preview = Label(row, "", 98, 38, 444, 27, 17, Muted);
            preview.supportRichText = false;
            Preview(preview, mod.Summary, 444);
            var state = Installed(mod) ? "   /   Installed" : queue.ContainsKey(mod.Id) ? "   /   Queued" : "";
            Label(row, $"v{mod.Version}   /   {mod.SideLabel}{state}", 98, 65, 444, 28, 17, Muted)
                .supportRichText = false;
            if (showQueue)
                Button(row, "Remove", 556, 25, 142, 52, Red, () => { queue.Remove(mod.Id); Draw(); });
            else
                Button(row, "Info", 556, 25, 142, 52, Accent, () =>
                {
                    listOffset = list.anchoredPosition.y;
                    browsing = mod;
                    Draw();
                });
        }
        _ = Task.Run(() => LoadIcons(icons, token), token);
    }

    bool Installed(RegistryMod mod) => File.Exists(mod.FilePath) ||
        mods.Plugins.Any(p => string.Equals(p.Metadata.GUID, mod.Id, StringComparison.OrdinalIgnoreCase));

    async Task LoadIcons(List<(RegistryMod Mod, RawImage Image)> icons, CancellationToken token)
    {
        foreach (var (mod, image) in icons)
        {
            if (token.IsCancellationRequested) return;
            try
            {
                var bytes = await ModRegistry.Icon(mod, token);
                MainThreadDispatcher.Enqueue(() =>
                {
                    if (token.IsCancellationRequested || image == null) return;
                    var texture = new Texture2D(2, 2);
                    registryIcons.Add(texture);
                    if (!ImageConversion.LoadImage(texture, bytes, true)) return;
                    var scale = 68f / Math.Max(texture.width, texture.height);
                    Place(image.gameObject, (68 - scale * texture.width) / 2, (68 - scale * texture.height) / 2,
                        scale * texture.width, scale * texture.height);
                    image.transform.parent.Find("Label").gameObject.SetActive(false);
                    image.texture = texture;
                    image.enabled = true;
                });
            }
            catch (Exception e) when (!token.IsCancellationRequested) { HAMHLog.Warn($"[Icon] {e.Message}"); }
        }
    }

    void DrawDetails(RegistryMod mod, CancellationToken token)
    {
        Button(body, "Back", 0, 2, 110, 45, Accent, Back);
        Label(body, mod.Name, 128, 0, 366, 52, 25).supportRichText = false;
        bool queued = queue.ContainsKey(mod.Id);
        var button = Button(body, Installed(mod) ? "Installed" : queued ? "Remove" : "Download",
            516, 2, 198, 45, queued ? Red : green, () =>
            {
                if (queued) queue.Remove(mod.Id);
                else queue[mod.Id] = mod;
                Back();
            });
        button.Component.interactable = !Installed(mod);

        void Back() { browsing = null; Draw(); }

        var loading = Label(body, "Loading...", 14, 74, 680, 42, 20, Muted);
        _ = Task.Run(async () =>
        {
            string description = "";
            try { description = await ModRegistry.Description(mod, token); }
            catch (Exception e) when (!token.IsCancellationRequested) { HAMHLog.Warn($"[Registry] {e.Message}"); }
            MainThreadDispatcher.Enqueue(() =>
            {
                if (token.IsCancellationRequested || loading == null) return;
                UnityEngine.Object.Destroy(loading.gameObject);
                ModDetails(mod, description);
            });
        }, token);
    }

    void ModDetails(RegistryMod mod, string description)
    {
        var page = Box(body, "Details", 0, 64, 714, 400, Color.clear);
        var header = Box(page, "Details header", 0, 0, 714, 96, Ink);
        void FieldLabel(int x, int width, string title, string value)
        {
            Label(header, title, x, 4, width, 24, 16, Muted);
            Label(header, value, x, 26, width, 36, 23);
        }
        FieldLabel(16, 128, "Version", mod.Version);
        FieldLabel(156, 204, "Author", mod.Author);
        FieldLabel(372, 180, "Required on", mod.SideLabel);
        FieldLabel(566, 132, "Size", (mod.Size + 1023) / 1024 + " KiB");
        Label(header, mod.Id, 16, 62, 680, 28, 16, Muted);

        int y = 108;
        void Heading(string title)
        {
            y += 12;
            Box(page, "Divider", 14, y, 686, 1, new Color(.55f, .8f, 1f, .28f));
            Label(page, title, 14, y + 6, 686, 38, 24, new Color(.4f, .9f, 1f));
            y += 50;
        }

        void Paragraph(string text, bool bullet = false)
        {
            int x = bullet ? 38 : 14;
            if (bullet) Box(page, "Bullet", 18, y + 12, 6, 6, Muted);
            var line = Label(page, "", x, y, 700 - x, 40, 20);
            line.resizeTextForBestFit = false;
            line.alignment = TextAnchor.UpperLeft;
            line.supportRichText = true;
            line.text = System.Text.RegularExpressions.Regex.Replace(text.Replace("<", "‹").Replace(">", "›"),
                @"\*\*([^*]+)\*\*", "<color=#ffdc8c>$1</color>");
            var height = Mathf.CeilToInt(line.preferredHeight) + 4;
            Place(line.gameObject, x, y, 700 - x, height);
            y += height;
        }

        Paragraph(mod.Summary);
        if (!string.IsNullOrWhiteSpace(description))
        {
            if (!description.TrimStart().StartsWith('#')) Heading("Description");
            foreach (var raw in description.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (raw.StartsWith('#')) Heading(raw.TrimStart('#', ' '));
                else if (raw.StartsWith("- ") || raw.StartsWith("* ")) Paragraph(raw[2..], true);
                else { y += 6; Paragraph(raw); }
            }
        }
        if (!string.IsNullOrWhiteSpace(mod.Notes))
        {
            Heading("Release notes");
            Paragraph(mod.Notes);
        }
        page.transform.SetParent(ScrollList(y + 10), false);
        Place(page, 0, 0, 714, y + 10);
    }

    void DownloadAll()
    {
        var batch = queue.Values.ToArray();
        dialog = Confirmation("Downloading...");
        var progress = dialog.transform.Find("Label").GetComponent<Text>();
        Button(dialog, "Cancel", 365, 326, 250, 60, Red, Cancel);
        download = new();
        var token = download.Token;
        _ = Task.Run(async () =>
        {
            var staged = new List<(string Temp, string File)>();
            try
            {
                foreach (var mod in batch)
                {
                    token.ThrowIfCancellationRequested();
                    var caption = $"Downloading {staged.Count + 1}/{batch.Length}\n{mod.Name}";
                    MainThreadDispatcher.Enqueue(() =>
                    {
                        if (!token.IsCancellationRequested && progress != null) progress.text = caption;
                    });
                    var temp = mod.FilePath + "." + Guid.NewGuid().ToString("N") + ".part";
                    staged.Add((temp, mod.FilePath));
                    await ModRegistry.Download(mod, temp, token);
                }
                MainThreadDispatcher.Enqueue(() =>
                {
                    int moved = 0;
                    try
                    {
                        if (token.IsCancellationRequested || frame == null) return;
                        foreach (var (temp, file) in staged)
                        {
                            File.Move(temp, file);
                            moved++;
                        }
                    }
                    catch (Exception e)
                    {
                        foreach (var entry in staged.Take(moved)) File.Delete(entry.File);
                        Failed(e);
                        return;
                    }
                    finally { Cleanup(); }
                    queue.Clear();
                    Cancel();
                    showQueue = false;
                    Draw();
                    dialog = Confirmation(batch.Length == 1 ? "Mod downloaded.\nQuit now?" : "Mods downloaded.\nQuit now?");
                    Button(dialog, "Keep playing", 202, 326, 275, 60, Red, Cancel);
                    Button(dialog, Changes > 0 ? "Save & Quit" : "Quit now", 503, 326, 275, 60, green,
                        () => Save(true, restart: true));
                });
            }
            catch (Exception e)
            {
                Cleanup();
                MainThreadDispatcher.Enqueue(() => Failed(e));
            }

            void Cleanup()
            {
                foreach (var entry in staged) File.Delete(entry.Temp);
            }

            void Failed(Exception e)
            {
                if (token.IsCancellationRequested || frame == null) return;
                HAMHLog.Warn($"[Registry] {e.Message}");
                Cancel();
                status.text = "Download failed.";
            }
        }, token);
    }
}
