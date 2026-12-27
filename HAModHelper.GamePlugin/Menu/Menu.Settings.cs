using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Systems;
using UnityEngine;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed partial class MenuWindow
{
    static bool updateInstalled;
    CancellationTokenSource? download;
    MenuSettings draft = MenuSettings.Current with { };
    int Changes => edits.Count + mods.Changes + (selected == original ? 0 : 1)
        + (draft == MenuSettings.Current ? 0 : 1) + (pendingLogin == null ? 0 : 1);

    void Undo()
    {
        edits.Clear();
        mods.Undo();
        pendingLogin = null;
        selected = original;
        custom = CustomText();
        draft = MenuSettings.Current with { };
        Draw();
    }

    void ApplySavedSettings(MenuSettings before)
    {
        if (before.Music != MenuSettings.Current.Music)
            MenuMusic.Apply(frame.transform.parent.gameObject);
    }

    void DrawSettings()
    {
        Label(body, "Settings", 14, 0, 600, 48, 27);
        var row = Box(body, "Music", 0, 60, 728, 78, Ink);
        Label(row, "Mod menu music", 16, 12, 490, 50, 23);
        Button(row, draft.Music ? "On" : "Off", 544, 14, 168, 48, draft.Music ? green : Accent, () =>
        {
            draft = draft with { Music = !draft.Music };
            Draw();
        });

        Label(body, "Client release", 14, 159, 700, 44, 25);
        Label(body, $"HAModHelper  {HAMHMod.Version}   /   {HAMHMod.BuildType}", 14, 212, 700, 36, 21);
        Label(body, $"Hybrid Animals  {Application.version}   /   Unity {Application.unityVersion}   /   Mod API {NetworkManager.ProtocolVersion}",
            14, 254, 700, 35, 19, Muted);
        Label(body, $"SHA-256:  {HAMHMod.AssemblyHash}", 14, 294, 700, 33, 17, Muted);
        var message = Label(body, updateInstalled ? "Restart to apply the update." : "Check for a newer HAModHelper release.",
            295, 367, 420, 50, 18, Muted);
        UniverseLib.UI.Models.ButtonRef check = null!;
        check = Button(body, updateInstalled ? "Update ready" : "Check for updates", 14, 366, 265, 54, Accent, Check);
        void Check()
        {
            if (updateInstalled) { RestartPrompt(); return; }
            CancelChecks();
            checks = new();
            var token = checks.Token;
            check.Component.interactable = false;
            message.text = "Checking...";
            _ = Task.Run(async () =>
            {
                HelperRelease? release = null;
                string result;
                try
                {
                    release = await HelperRelease.Check(token);
                    result = release == null ? "You're up to date." : $"HAModHelper {release.Version} is available.";
                }
                catch (Exception e)
                {
                    if (token.IsCancellationRequested) return;
                    result = "Update unavailable. Try again later.";
                    HAMHLog.Warn($"[Updates] {e.Message}");
                }
                MainThreadDispatcher.Enqueue(() =>
                {
                    if (token.IsCancellationRequested || message == null) return;
                    check.Component.interactable = true;
                    message.text = result;
                    if (dialog == null && release != null) DownloadPrompt(release);
                });
            }, token);
        }
    }

    void DownloadPrompt(HelperRelease release)
    {
        var current = typeof(HAMHMod).Assembly.GetName().Version!.ToString(3);
        dialog = Confirmation("A new HAModHelper version is available.\n" +
            $"Your version: {current} / Available update: {release.Version}\n" +
            "Would you like to download this update?");
        Button(dialog, "Cancel", 202, 326, 275, 60, Red, Cancel);
        UniverseLib.UI.Models.ButtonRef accept = null!;
        accept = Button(dialog, "Download", 503, 326, 275, 60, green, () =>
        {
            accept.ButtonText.text = "Updating...";
            accept.Component.interactable = false;
            download = new();
            var token = download.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    var data = await release.Download(token);
                    MainThreadDispatcher.Enqueue(() =>
                    {
                        if (token.IsCancellationRequested || frame == null) return;
                        try { release.Install(data); }
                        catch (Exception e) { UpdateFailed(e); return; }
                        updateInstalled = true;
                        Cancel();
                        Draw();
                        RestartPrompt();
                    });
                }
                catch (Exception e)
                {
                    MainThreadDispatcher.Enqueue(() =>
                    {
                        if (!token.IsCancellationRequested && frame != null) UpdateFailed(e);
                    });
                }
            }, token);
        });
    }

    void UpdateFailed(Exception error)
    {
        Cancel();
        status.text = "Update failed. Please try again.";
        HAMHLog.Warn($"[Updates] {error.Message}");
    }

    void RestartPrompt()
    {
        dialog = Confirmation("An update has been downloaded for HAModHelper.\n" +
            "Would you like to restart to apply it?");
        Button(dialog, "Later", 202, 326, 275, 60, Red, Cancel);
        Button(dialog, Changes > 0 ? "Save & Quit" : "Quit now", 503, 326, 275, 60, green,
            () => Save(true, restart: true));
        Label(dialog, "Reopen FusionCore after quitting.", 135, 410, 710, 42, 21, Muted)
            .alignment = TextAnchor.MiddleCenter;
    }
}
