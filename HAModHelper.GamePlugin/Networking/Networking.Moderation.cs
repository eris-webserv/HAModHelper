using HAModHelper.GamePlugin.Core.Events;
using HAModHelper.GamePlugin.Moderation;
using HAModHelper.GamePlugin.Networking.Events;

namespace HAModHelper.GamePlugin.Networking.Systems;

public sealed partial class NetworkManager
{
    public const byte OpAccessDenied = 0xE3;
    public const byte OpModeration = 0xE4;
    internal const byte OpReview = 0xE5;
    internal bool CanReview { get; private set; }
    internal bool CanManageAccounts { get; private set; }
    public bool IsGlobalModerator { get; private set; }
    string? friendDenial;

    public bool BanPlayer(string username, int seconds, bool appealable, string reason)
    {
        if (!IsGlobalModerator || string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(reason)
            || reason.Length > 256 || (seconds <= 0 && seconds != -1)) return false;
        return SendModeration(1, packet =>
        {
            packet.PutString(username.Trim().ToLowerInvariant());
            packet.PutLong(seconds);
            packet.PutByte((byte)(appealable ? 1 : 0));
            packet.PutString(reason.Trim());
        });
    }

    public bool UnbanPlayer(string username) =>
        IsGlobalModerator && !string.IsNullOrWhiteSpace(username) &&
        SendModeration(2, packet => packet.PutString(username.Trim().ToLowerInvariant()));

    bool SendModeration(byte action, Action<Packet>? write = null) =>
        SendFriend(OpModeration, packet =>
        {
            packet.PutByte(action);
            write?.Invoke(packet);
        });

    internal bool RequestReview(int request, byte action, Action<Packet> write) =>
        CanReview && IsGlobalModerator && SendFriend(OpReview, packet =>
        {
            packet.PutLong(request);
            packet.PutByte(action);
            write(packet);
        });

    internal void ReviewResult(Packet packet)
    {
        if (CanReview && IsGlobalModerator) ModeratorMenu.Receive(packet);
    }

    bool SendFriend(byte opcode, Action<Packet> write)
    {
        var receiver = FriendServerReceiver.Instance;
        if (!IsHampFriendServer || receiver == null || receiver.connection == null) return false;
        var packet = new Packet();
        packet.PutByte(opcode);
        write(packet);
        receiver.connection.Send(packet, Connection.priority.DEFAULT);
        return true;
    }

    internal void ModerationResult(Packet packet)
    {
        IsGlobalModerator = packet.GetByte() == 1;
        var message = packet.GetString();
        ModeratorMenu.Refresh();
        if (message.Length == 0) return;
        ModeratorMenu.Result(message);
        EventBus.Instance.Fire(new ModerationResultEvent(message));
    }

    internal void Denied(Packet packet, bool game)
    {
        var applied = DateTimeOffset.FromUnixTimeSeconds(unchecked((uint)packet.GetLong()));
        var ban = new AccessDeniedEvent(game, applied, packet.GetLong(), packet.GetByte() == 1, packet.GetString());
        if (game) _pendingKickReason = ban.ToString();
        else friendDenial = ban.ToString();
        EventBus.Instance.Fire(ban);
    }

    internal void ResetFriends()
    {
        CanManageAccounts = CanReview = IsHampFriendServer = IsGlobalModerator = false;
        FriendServerIdent = "";
        friendDenial = null;
        ModeratorMenu.Refresh();
    }

    internal void FriendsDisconnected()
    {
        var message = friendDenial;
        ResetFriends();
        if (message != null && PopupControl.Instance != null)
            PopupControl.Instance.ShowMessage(message, PopupControl.context.message);
    }
}
