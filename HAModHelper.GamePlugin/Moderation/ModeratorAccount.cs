using HAModHelper.GamePlugin.Networking.Systems;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI.Models;

namespace HAModHelper.GamePlugin.Moderation;

internal static partial class ModeratorMenu
{
    sealed record Account(string Name, string Display, bool Moderator, string? Ban, bool Online);
    static Account? selected;
    static InputFieldRef? newCode;

    static void ClearAccount()
    {
        if (newCode?.Component != null) newCode.Text = "";
        newCode = null;
        selected = null;
    }

    static void AccountPage(Account account, string title, Action back)
    {
        Page(false);
        selected = account;
        Button(body, "Back", -325, 275, 170, Blue, back);
        Label(body, title, 94, 275, 585, 32);
        Label(body, account.Name, 0, 187, 800, 30, TextAnchor.MiddleCenter);
    }

    static void Player(Account account)
    {
        AccountPage(account, account.Display, () => Players(playerPage));
        bool self = account.Name == PlayerData.Instance.GetGlobalString("username_lower");
        if (serverMode) { ServerPlayer(account, self); return; }
        if (account.Moderator && !self) { Result("Global moderator"); return; }

        Label(body, "Display name", 0, 123, 780, 23, color: Muted);
        var display = Field("Display name", -116, 60, 548, 128);
        display.Text = account.Display;
        var apply = Button(body, "Set name", 286, 60, 208, Green, () =>
            Fetch(4, p => { p.PutString(account.Name); p.PutString(display.Text.Trim()); }));
        apply.Component.interactable = Network.CanManageAccounts;
        if (account.Moderator) { Result("Global moderator"); return; }

        var reset = Button(body, "Reset rand_code", 0, -50, 380, Blue, () => ConfirmReset(account));
        reset.Component.interactable = Network.CanManageAccounts;
        bool banned = account.Ban != null;
        Button(body, banned ? "View ban" : "Ban", 0, -165, 380, Red, () => BanPage(account));
    }

    static void ConfirmReset(Account account)
    {
        AccountPage(account, "Reset rand_code", () => Player(account));
        Label(body, "Reset this player's rand_code?\nThis will sign them out.", 0, 36, 770, 32, TextAnchor.MiddleCenter)
            .rectTransform.sizeDelta = new Vector2(770, 125);
        Button(body, "Cancel", -175, -130, 300, Blue, () => Player(account));
        ButtonRef reset = null!;
        reset = Button(body, "Reset", 175, -130, 300, Red, () =>
        {
            reset.Component.interactable = false;
            Fetch(5, p => p.PutString(account.Name));
        });
    }

    static void NewCode(Account account, string value)
    {
        AccountPage(account, "New rand_code", () => Player(account));
        var field = Field("rand_code", 0, 65, 785, 32);
        newCode = field;
        field.Component.readOnly = true;
        field.Component.inputType = InputField.InputType.Password;
        field.Component.asteriskChar = '*';
        field.Text = value;
        ButtonRef show = null!;
        show = Button(body, "Show", -175, -65, 300, Blue, () =>
        {
            bool reveal = field.Component.inputType == InputField.InputType.Password;
            field.Component.inputType = reveal ? InputField.InputType.Standard : InputField.InputType.Password;
            field.Component.ForceLabelUpdate();
            show.ButtonText.text = reveal ? "Hide" : "Show";
        });
        Button(body, "Copy", 175, -65, 300, Blue, () =>
        {
            GUIUtility.systemCopyBuffer = field.Text;
            Result("Copied.");
        });
    }

    static void BanPage(Account account)
    {
        string name = account.Name;
        AccountPage(account, serverMode ? "Server ban" : account.Ban == null ? "Ban player" : "Ban details", () => Player(account));
        if (account.Ban != null)
        {
            var info = Label(body, account.Ban, 0, 32, 790, 27, TextAnchor.MiddleCenter);
            info.rectTransform.sizeDelta = new Vector2(790, 218);
            Button(body, "Unban", 0, -162, 260, Green, () =>
            {
                if (serverMode) Send(StaffAction.Unban, p => p.PutString(name));
                else Result(Network.UnbanPlayer(name) ? "Sent." : "Unavailable.");
            });
            return;
        }

        var reason = Field("Reason", 0, 85, 780, 256);
        var duration = Field("Seconds (-1 = permanent)", -176, -18, 428, 10);
        bool appeal = true;
        ButtonRef toggle = null!;
        toggle = Button(body, "Appealable: Yes", 231, -18, 318, Blue, () =>
        {
            appeal = !appeal;
            toggle.ButtonText.text = appeal ? "Appealable: Yes" : "Appealable: No";
        });
        Button(body, "Ban", 0, -162, 260, Red, () =>
        {
            if (!int.TryParse(duration.Text, out int seconds) || (seconds != -1 && seconds <= 0))
            {
                Result("Enter seconds or -1.");
                return;
            }
            if (serverMode)
            {
                if (string.IsNullOrWhiteSpace(reason.Text)) { Result("Enter a reason."); return; }
                Send(StaffAction.Ban, p =>
                {
                    p.PutString(name);
                    p.PutLong(seconds);
                    p.PutByte((byte)(appeal ? 1 : 0));
                    p.PutString(reason.Text.Trim());
                });
            }
            else Result(Network.BanPlayer(name, seconds, appeal, reason.Text) ? "Sent." : "Enter a reason.");
        });
    }
}
