using HAModHelper.GamePlugin.Base.Events;
using HAModHelper.GamePlugin.Entities.Systems;
using UnityEngine;

namespace HAModHelper.GamePlugin.Entities.Events;

/// <summary>
/// Fired when a spawned entity (a game mob/Combatant) is killed. Fires once, on
/// the killing blow. <see cref="Killer"/> is the GameObject that dealt the
/// finishing hit, or null for an environmental/unattributed death.
/// </summary>
public class EntityKilledEvent : BaseEvent
{
    public Entity Entity { get; }
    public GameObject? Killer { get; }

    public EntityKilledEvent(Entity entity, GameObject? killer)
    {
        Entity = entity;
        Killer = killer;
    }
}

/// <summary>
/// Fired when a spawned entity is removed from the world — distance deload or the
/// cleanup that follows a death. A killed entity therefore raises
/// <see cref="EntityKilledEvent"/> first and this later when its object is torn down.
/// </summary>
public class EntityDespawnedEvent : BaseEvent
{
    public Entity Entity { get; }

    public EntityDespawnedEvent(Entity entity) => Entity = entity;
}
