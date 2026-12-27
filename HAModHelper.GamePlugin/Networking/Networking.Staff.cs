using HAModHelper.GamePlugin.Moderation;

namespace HAModHelper.GamePlugin.Networking.Systems;

internal enum StaffAction : byte
{
    Players = 1, GoTo, Bring, Kick, Ban, Unban, Claim, Bypass, Sword
}

public sealed partial class NetworkManager
{
    public bool IsServerModerator { get; private set; }
    public bool ServerPvp { get; private set; }
    public bool BypassClaims { get; private set; }
    public bool PersonalPvp { get; private set; }
    bool claimRequested;

    void ResetStaff()
    {
        IsServerModerator = ServerPvp = BypassClaims = PersonalPvp = claimRequested = false;
        ModeratorMenu.Refresh();
    }

    internal bool Staff(StaffAction action, Action<Packet>? write = null)
    {
        if (!IsServerModerator || IsRelay || !_serverChannels.Contains(StaffChannel)) return false;
        var sent = SendChannelMessage(StaffChannel, packet =>
        {
            packet.PutByte((byte)action);
            write?.Invoke(packet);
        });
        if (action == StaffAction.Claim) claimRequested = sent;
        return sent;
    }

    void HandleStaff(Packet packet)
    {
        if (!IsHAMPServer || IsRelay || !_serverChannels.Contains(StaffChannel)) return;
        switch (packet.GetByte())
        {
            case 0:
                IsServerModerator = packet.GetByte() == 1;
                ServerPvp = packet.GetByte() == 1;
                BypassClaims = packet.GetByte() == 1 && IsServerModerator;
                PersonalPvp = packet.GetByte() == 1 && IsServerModerator && !ServerPvp;
                if (!IsServerModerator) claimRequested = false;
                ModeratorMenu.Refresh();
                ModeratorMenu.UpdateTools();
                break;
            case 1 when IsServerModerator:
                ModeratorMenu.Receive(packet, true);
                break;
            case 2:
                ModeratorMenu.ServerResult(packet.GetString());
                break;
            case 3 when IsServerModerator && claimRequested:
                claimRequested = false;
                if (inventory_ctr.Instance != null)
                    inventory_ctr.Instance.GiveItem("Admin Land Claim", 1, null);
                break;
        }
    }
}
