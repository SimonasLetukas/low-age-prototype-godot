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

    void RaiseGameLost(Player player);
}
