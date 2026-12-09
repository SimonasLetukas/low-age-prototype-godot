using System;
using System.Linq;
using Godot;
using Behaviour = LowAgeCore.Behaviour;
using InterceptDamage = LowAgeCore.InterceptDamage;

public partial class InterceptDamageNode : BehaviourNode, INodeFromBlueprint<Data.InterceptDamage>
{
    private const string ScenePath = @"res://app/shared/game/behaviours/InterceptDamageNode.tscn";
    private static InterceptDamageNode Instance() => CachedResources.Instantiate<InterceptDamageNode>(ScenePath);
    public static InterceptDamageNode InstantiateAsChild(Data.InterceptDamage blueprint, Node parentNode, EffectChain history, 
        EntityNode parentEntity)
    {
        var behaviour = Instance();
        parentNode.AddChild(behaviour);
        behaviour.History = history;
        behaviour.Parent = parentEntity;
        behaviour.SetBlueprint(blueprint);
        return behaviour;
    }
    
    private Data.InterceptDamage Blueprint { get; set; } = null!;

    public void SetBlueprint(Data.InterceptDamage blueprint)
    {
        Blueprint = blueprint;
        base.SetBlueprint(blueprint);
    }

    protected override Behaviour CreateBehaviour() => new InterceptDamage(Blueprint);

    private InterceptDamage InterceptDamage => (InterceptDamage)Behaviour;

    /// <inheritdoc cref="Core.InterceptDamage.HasMultiplication"/>
    public bool HasMultiplication() => InterceptDamage.HasMultiplication();

    public (int Damage, DamageType DamageType) Resolve(int damage, DamageType damageType, ActorNode from)
    {
        if (InterceptDamage.CanIntercept(damageType) is false)
            return (damage, damageType);

        var (adjustedDamage, adjustedDamageType) = InterceptDamage.GetDamageDealtInstead(damage, damageType,
            History.StatsAt(from.Entity, Parent.Entity));

        if (InterceptDamage.ConsumeInterception())
            EndBehaviour(true);

        return (adjustedDamage, adjustedDamageType);
    }
}
