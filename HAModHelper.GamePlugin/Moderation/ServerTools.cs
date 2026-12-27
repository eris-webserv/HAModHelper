using HAModHelper.GamePlugin.Networking.Systems;
using UnityEngine;

namespace HAModHelper.GamePlugin.Moderation;

internal static partial class ModeratorMenu
{
    static Font? symbols;

    static void Send(StaffAction action, Action<Packet>? write = null)
    {
        if (!Network.Staff(action, write)) Result("Unavailable.");
    }

    internal static void ServerResult(string message)
    {
        if (serverMode) Result(message);
    }

    static void ServerPlayer(Account account, bool self)
    {
        if (self) { Result("You"); return; }
        void Target(StaffAction action) => Send(action, p => p.PutString(account.Name));

        Button(body, account.Online ? "Teleport to" : "Last position", -196, 70, 360, Blue,
            () => Target(StaffAction.GoTo));
        Button(body, "Bring here", 196, 70, 360, Blue, () => Target(StaffAction.Bring))
            .Component.interactable = account.Online && !account.Moderator;
        if (account.Moderator) { Result("Server moderator"); return; }
        Button(body, "Kick", -196, -44, 360, Red, () => Target(StaffAction.Kick))
            .Component.interactable = account.Online;
        Button(body, account.Ban == null ? "Ban" : "View ban", 196, -44, 360, Red, () => BanPage(account));
    }

    internal static void UpdateTools()
    {
        if (Open && utilities) Utilities();
    }

    static void Utilities()
    {
        Page(true);
        Button(body, "Mod Land Claim", 0, 160, 500, Blue, () => Send(StaffAction.Claim));
        Button(body, Network.BypassClaims ? "Bypass Claims: On" : "Bypass Claims: Off",
            0, 48, 500, Network.BypassClaims ? Green : Ink,
            () => Send(StaffAction.Bypass, p => p.PutByte((byte)(Network.BypassClaims ? 0 : 1))));
        if (Network.ServerPvp) return;
        var sword = Button(body, "⚔", 0, -64, 500, Network.PersonalPvp ? Red : Ink,
            () => Send(StaffAction.Sword, p => p.PutByte((byte)(Network.PersonalPvp ? 0 : 1))));
        if (symbols == null) symbols = UnityEngine.Font.CreateDynamicFontFromOSFont("Noto Sans Symbols", 48);
        if (symbols != null) sword.ButtonText.font = symbols;
        sword.ButtonText.fontSize = 46;
    }
}
