using HAModHelper.GamePlugin.Core;
using HAModHelper.GamePlugin.Networking.Systems;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Models;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal sealed partial class MenuWindow
{
    FriendEndpoint original, selected;
    string custom;
    static Sprite? star;
    CancellationTokenSource? checks, customCheck;

    static FriendEndpoint CurrentServer()
    {
        var (host, port, _) = ServerControl.GetFriendServer();
        return new(host.ToLowerInvariant(), port);
    }

    string CustomText() => FriendEndpoint.Bundled.Any(s => s.Address == selected) ? "" : selected.ToString();

    internal void CancelChecks()
    {
        foreach (var icon in registryIcons) UnityEngine.Object.Destroy(icon);
        registryIcons.Clear();
        customCheck?.Cancel();
        customCheck?.Dispose();
        customCheck = null;
        checks?.Cancel();
        checks?.Dispose();
        checks = null;
    }

    void DrawOnline()
    {
        checks = new();
        Label(body, "Friend servers", 14, 0, 350, 46, 27);
        Button(body, "Account", 380, 0, 158, 45, Accent, Account);
        Button(body, "Refresh", 556, 0, 158, 45, Accent, Draw);
        var buttons = new Dictionary<FriendEndpoint, ButtonRef>();
        ButtonRef use = null!;
        var selection = Label(body, "", 14, 404, 700, 30, 18);
        int y = 58;
        foreach (var (name, address) in FriendEndpoint.Bundled)
        {
            var row = Box(body, name, 0, y, 728, 91, Ink);
            bool primary = address == FriendEndpoint.Default;
            Label(row, primary ? name : $"{name}   /   {address}", 14, 5, 514, 38, 22);
            if (primary) AddStar(row);
            var info = Label(row, "", 14, 44, 536, 38, 18, Muted);
            Probe(address, info, checks.Token);
            buttons[address] = Button(row, "Select", 558, 19, 155, 50, Accent, () => Choose(address));
            y += 100;
        }

        Label(body, "Custom Friend server", 14, y, 700, 40, 22);
        var field = Field(body, "Endpoint", "Hostname or IPv4 address[:port]", 14, y + 48, 392);
        field.Text = custom;
        var result = Label(body, "", 14, y + 105, 700, 36, 18, Muted);
        use = Button(body, "Select", 558, y + 48, 155, 52, Accent, () => Check(true));
        Button(body, "Ping", 416, y + 48, 128, 52, Ink, () => Check(false));
        field.OnValueChanged += value =>
        {
            if (body == null || result == null || value == custom) return;
            customCheck?.Cancel();
            custom = value;
            result.text = "";
            Highlight(use, !buttons.ContainsKey(selected) && FriendEndpoint.Parse(custom) == selected);
        };
        Choose(selected);
        if (!buttons.ContainsKey(selected) && FriendEndpoint.Parse(custom) == selected) PingCustom(selected);
        Label(body, "Only select trusted servers. Login sends your saved Friend credentials.", 14, 435, 710, 27, 16, new Color(1, .79f, .41f));

        void Highlight(ButtonRef button, bool active)
        {
            button.ButtonText.text = active ? "SELECTED" : "SELECT";
            UniverseLib.RuntimeHelper.SetColorBlockAuto(button.Component, active ? green : Accent);
        }

        void Choose(FriendEndpoint endpoint)
        {
            selected = endpoint;
            foreach (var (address, button) in buttons) Highlight(button, address == selected);
            Highlight(use, !buttons.ContainsKey(selected) && FriendEndpoint.Parse(custom) == selected);
            var name = FriendEndpoint.Bundled.FirstOrDefault(s => s.Address == selected).Name;
            selection.text = $"Selected: {name ?? selected.ToString()}";
            UpdateFooter();
        }

        void PingCustom(FriendEndpoint endpoint)
        {
            customCheck?.Cancel();
            customCheck?.Dispose();
            customCheck = new();
            Probe(endpoint, result, customCheck.Token);
        }

        void Check(bool select)
        {
            custom = field.Text;
            if (FriendEndpoint.Parse(custom) is not { } endpoint)
            {
                result.text = "Enter a hostname or IPv4 address with an optional port (1-65535).";
                return;
            }
            if (select) Choose(endpoint);
            else PingCustom(endpoint);
        }
    }

    internal static Image? AddStar(GameObject row)
    {
        if (star == null)
        {
            var ratings = ResourceControl.Instance.LoadWindowSynchronously("Rating Stars");
            if (ratings == null) return null;
            star = ratings.GetComponentsInChildren<Image>(true).Select(i => i.sprite)
                .FirstOrDefault(s => s != null && s.name == "rating_star");
        }
        if (star == null) return null;
        var icon = UIFactory.CreateUIObject("Star", row).AddComponent<Image>();
        icon.sprite = star;
        icon.color = new Color(1, .82f, .18f);
        icon.raycastTarget = false;
        Place(icon.gameObject, 72, 12, 24, 24);
        return icon;
    }

    static void Probe(FriendEndpoint address, Text label, CancellationToken token)
    {
        label.text = "Checking...";
        _ = Task.Run(async () =>
        {
            string summary;
            try { summary = await address.Ping(token); }
            catch (Exception e) { summary = $"Probe unavailable: {e.GetType().Name}"; }
            MainThreadDispatcher.Enqueue(() =>
            {
                if (!token.IsCancellationRequested && label != null) label.text = summary;
            });
        }, token);
    }
}
