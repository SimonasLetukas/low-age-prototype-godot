namespace LowAgeCore;

/// <summary>
/// Carries out the operations of core effects on the game's core entities.
/// </summary>
public sealed class EffectHost(Blueprint content) : IEffectHost
{
    public (int Damage, bool IsLethal) ReceiveDamage(Actor target, Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation)
        => target.ReceiveDamage(source, amount, type, ignoreArmour, ignoreShields, isSimulation);

    public void Heal(Actor target, int amount, bool isShields) => target.Heal(amount, isShields);

    public void Destroy(Entity target, Entity? source, bool triggersOnDeathBehaviours)
        => target.Destroy(source, triggersOnDeathBehaviours);

    public void AddBehaviours(Entity target, IEnumerable<BehaviourId> behaviours, EffectChain history)
        => target.AddBehaviours(behaviours, history, content);
}
