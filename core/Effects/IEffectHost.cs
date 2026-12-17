using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Operations effects perform on entities that are still carried out by the engine layer (they involve behaviour
/// nodes, notifications and destruction of views). Moves into the core with the entity lifecycle.
/// </summary>
public interface IEffectHost
{
    /// <summary>The damage pipeline of the target: type resolution, interception, armour, shields, health.</summary>
    (int Damage, bool IsLethal) ReceiveDamage(Actor target, Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation);

    void Heal(Actor target, int amount, bool isShields);

    void Destroy(Entity target, Entity? source, bool triggersOnDeathBehaviours);

    void AddBehaviours(Entity target, IEnumerable<BehaviourId> behaviours, EffectChain history);

    /// <summary>Holds tiles for an entity coming there (see <see cref="GameMap.Reserve"/>).</summary>
    void Reserve(Reservation reservation);

    void Release(Reservation reservation);

    /// <summary>Whether the unit could be on the tile right away (see <see cref="GameMap.CanStandOn"/>).</summary>
    bool CanStandOn(Unit unit, Tile tile);

    /// <summary>Moves the unit to the tile at once (see <see cref="GameMap.TeleportUnit"/>).</summary>
    void Teleport(Unit unit, Tile to);
}
