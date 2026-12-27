using HAModHelper.GamePlugin.Networking.Systems;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI.Models;

namespace HAModHelper.GamePlugin.Moderation;

internal static partial class ModeratorMenu
{
    static int request, playerPage, reportPage, detailPage;
    static string query = "";
    static InputFieldRef search = null!;

    static void Fetch(byte action, Action<Packet> write)
    {
        Result(Network.RequestReview(++request, action, write) ? "Loading..." : "Server update required.");
    }

    internal static void Receive(Packet packet, bool server = false)
    {
        if (!Open || serverMode != server || packet.GetLong() != request) return;
        int action = packet.GetByte();
        if (action == 3) { Result(packet.GetString()); return; }
        if (action is 4 or 5)
        {
            string name = packet.GetString();
            if (selected?.Name != name) return;
            if (action == 4)
            {
                Player(selected with { Display = packet.GetString() });
                Result("Display name saved.");
            }
            else NewCode(selected, packet.GetString());
            return;
        }
        bool more = packet.GetByte() == 1;
        Result("");
        if (action == 2) { Detail(packet, more); return; }
        if (action != 0 && action != 1) return;
        int count = packet.GetByte();
        if (count == 0) Result(action == 0 ? "No players found." : "No reports.");
        var list = Scroll(108 * count).gameObject;
        for (int i = 0; i < count; i++)
        {
            if (action == 0) PlayerRow(list, i, packet);
            else ReportRow(list, i, packet);
        }
        if (action == 0) Pager(playerPage, more, Players);
        else Pager(reportPage, more, Reports);
    }

    static void Pager(int page, bool more, Action<int> change)
    {
        if (page > 0) Button(body, "Prev", -325, -276, 170, Blue, () => change(page - 1));
        if (more) Button(body, "Next", 325, -276, 170, Blue, () => change(page + 1));
    }

    static void Players(int page = 0)
    {
        Page(false);
        playerPage = page;
        search = Field("Username or display name", -105, 275, 614, 32);
        search.Text = query;
        Button(body, "Search", 322, 275, 180, Blue, () =>
        {
            query = search.Text.Trim();
            Players();
        });
        if (serverMode)
        {
            int id = ++request;
            Send(StaffAction.Players, p => { p.PutLong(id); p.PutString(query); p.PutLong(page); });
        }
        else Fetch(0, p => { p.PutString(query); p.PutLong(page); });
    }

    static void PlayerRow(GameObject list, int index, Packet p)
    {
        var name = p.GetString();
        var display = p.GetString();
        bool online = p.GetByte() == 1;
        bool mod = p.GetByte() == 1;
        string? ban = null;
        if (p.GetByte() == 1)
        {
            p.GetLong();
            int seconds = p.GetLong();
            bool appeal = p.GetByte() == 1;
            var until = seconds < 0 ? "Permanent" : $"Until {DateTimeOffset.Now.AddSeconds(seconds):g}";
            ban = $"{until} / {(appeal ? "Appealable" : "No appeal")}\n{p.GetString()}";
        }
        var state = ban != null ? "Banned" : online ? "Online" : "Offline";
        var row = Row(list, index, display, $"{name}   /   {state}" + (mod ? "   /   Moderator" : ""));
        var account = new Account(name, display, mod, ban, online);
        Button(row, "View", 300, 0, 150, Blue, () => Player(account));
    }

    static void Reports(int page = 0)
    {
        Page(true);
        reportPage = page;
        Label(body, "Reports", -100, 275, 605, 32);
        Button(body, "Refresh", 320, 275, 180, Blue, () => Reports());
        Fetch(1, p => p.PutLong(page));
    }

    static void ReportRow(GameObject list, int index, Packet p)
    {
        int id = p.GetLong();
        var reporter = p.GetString();
        var date = p.GetString();
        var reviewer = p.GetString();
        var state = reviewer.Length == 0 ? "Open" : "Reviewed by " + reviewer;
        var row = Row(list, index, $"#{id}   /   {reporter}", $"{date} UTC   /   {state}");
        Button(row, "View", 300, 0, 150, Blue, () => ShowReport(id));
    }

    static void ShowReport(int id, int page = 0, bool? reviewed = null)
    {
        Page(true);
        detailPage = page;
        Button(body, "Back", -325, 275, 170, Blue, () => Reports(reportPage));
        if (reviewed is bool done)
            Fetch(3, p => { p.PutLong(id); p.PutByte((byte)(done ? 1 : 0)); });
        else Fetch(2, p => { p.PutLong(id); p.PutLong(page); });
    }

    static void Detail(Packet p, bool more)
    {
        int id = p.GetLong();
        var reporter = p.GetString();
        var date = p.GetString();
        var reviewer = p.GetString();
        Label(body, $"#{id}   /   {reporter}", -12, 291, 410, 28);
        Label(body, date + " UTC", -12, 252, 410, 22, color: Muted);
        bool done = reviewer.Length != 0;
        Button(body, done ? "Reopen" : "Reviewed", 302, 275, 216, done ? Blue : Green,
            () => ShowReport(id, 0, !done));
        var text = Label(body, p.GetString(), 0, 0, 775, 25, TextAnchor.UpperLeft);
        text.resizeTextForBestFit = false;
        int height = Mathf.CeilToInt(text.preferredHeight) + 20;
        text.transform.SetParent(Scroll(height), false);
        var rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
        rect.sizeDelta = new Vector2(775, height);
        rect.anchoredPosition = new Vector2(-6, -6);
        Pager(detailPage, more, page => ShowReport(id, page));
    }
}
