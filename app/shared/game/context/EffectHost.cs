using System.Collections.Generic;

/// <summary>
/// Carries out the operations of core effects that still go through entity nodes.
/// </summary>
public sealed class EffectHost : IEffectHost
{
    public (int Damage, bool IsLethal) ReceiveDamage(Core.Actor target, Core.Actor source, int amount, 
        DamageType type, bool ignoreArmour, bool ignoreShields, bool isSimulation) 
        => ((ActorNode)target.ToNode()).ReceiveDamage((ActorNode)source.ToNode(), amount, type, ignoreArmour, 
            ignoreShields, isSimulation);

    public void Heal(Core.Actor target, int amount, bool isShields) 
        => ((ActorNode)target.ToNode()).Heal(amount, isShields);

    public void Destroy(Core.Entity target, Core.Entity? source, bool triggersOnDeathBehaviours) 
        => target.ToNode().Destroy(source?.ToNode(), triggersOnDeathBehaviours);

    public void AddBehaviours(Core.Entity target, IEnumerable<BehaviourId> behaviours, EffectChain history) 
        => target.ToNode().Behaviours.AddBehaviours(behaviours, history);

    public void RaiseGameLost(Player player) => EventBus.Instance.RaiseGameLost(player);
}
