using HAModHelper.GamePlugin.Core;
using UnityEngine;

namespace HAModHelper.GamePlugin.Entities.Systems;

/// <summary>
/// A snapshot of a spawned entity (a game "mob" / Combatant) at the moment it was
/// captured. The scalar fields are copied at construction so they stay valid even
/// if the underlying GameObject is later destroyed (e.g. when read inside a
/// despawn event). The raw <see cref="GameObject"/> and <see cref="Combatant"/>
/// are exposed for advanced/live use.
/// </summary>
public sealed class Entity
{
    public GameObject GameObject { get; internal set; }
    public Combatant Combatant { get; internal set; }

    /// <summary>Combat name — for players this is the username; for mobs, the creature name.</summary>
    public string Name { get; internal set; }
    public float Hp { get; internal set; }
    public int MaxHp { get; internal set; }
    /// <summary>The mob category (<c>Combatant.mob_type</c>) — e.g. mineral, companion.</summary>
    public Combatant.TYPE_T MobType { get; internal set; }
    public bool IsDead { get; internal set; }
    public string OriginZone { get; internal set; }
    public Vector3 Position { get; internal set; }

    public void Refresh()
    {
        Name       = Combatant.combat_name ?? "";
        Hp         = Combatant.hp;
        MaxHp      = Combatant.HP_max;
        MobType    = Combatant.mob_type;
        IsDead     = Combatant.is_dead;
        OriginZone = Combatant.origin_zone ?? "";
        Position   = GameObject != null ? GameObject.transform.position : Vector3.zero;
    }

    internal Entity(GameObject go, Combatant combatant)
    {
        GameObject = go;
        Combatant  = combatant;
        Name       = combatant.combat_name ?? "";
        Hp         = combatant.hp;
        MaxHp      = combatant.HP_max;
        MobType    = combatant.mob_type;
        IsDead     = combatant.is_dead;
        OriginZone = combatant.origin_zone ?? "";
        Position   = go != null ? go.transform.position : Vector3.zero;
    }
}

/// <summary>
/// Read access to the entities (mobs) currently spawned in the world, backed by
/// the game's <c>MobControl.active_combatants</c> registry. Despawn/kill events
/// live in <c>HAModHelper.GamePlugin.Entities.Events</c>.
/// </summary>
public sealed class EntityManager
{
    public static EntityManager Instance { get; } = new EntityManager();
    private EntityManager() { }

    public void Initialize() { }

    /// <summary>
    /// Returns a snapshot of every entity currently spawned in the world. Empty
    /// when MobControl isn't available (e.g. on the menu) or on error.
    /// </summary>
    public List<Entity> GetSpawnedEntities()
    {
        var result = new List<Entity>();
        try
        {
            var mc = MobControl.Instance;
            if (mc == null || mc.active_combatants == null)
                return result;

            foreach (var kvp in mc.active_combatants)
            {
                var go = kvp.Value;
                if (go == null) continue;
                var combatant = go.GetComponent<Combatant>();
                if (combatant == null) continue;
                result.Add(new Entity(go, combatant));
            }
        }
        catch (Exception e)
        {
            HAMHMod.Logger.LogError($"[HAMH-ENT] GetSpawnedEntities failed: {e}");
        }
        return result;
    }
}
