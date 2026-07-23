using HAModHelper.GamePlugin.Core.Events;

namespace HAModHelper.GamePlugin.Perks.Events;
public class PerkCastEvent : BaseEvent
{
    public string PerkId { get; }
    public PerkCastEvent(string perkId)
    {
        PerkId = perkId;
    }
}