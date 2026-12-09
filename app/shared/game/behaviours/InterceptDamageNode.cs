using System;
using System.Linq;
using Godot;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Flags;
using Behaviour = LowAgeCore.Behaviours.Behaviour;
using InterceptDamage = LowAgeCore.Behaviours.InterceptDamage;

public partial class InterceptDamageNode : BehaviourNode, INodeFromBlueprint<LowAgeData.Domain.Behaviours.InterceptDamage>
{
    private const string ScenePath = @"res://app/shared/game/behaviours/InterceptDamageNode.tscn";
    private static InterceptDamageNode Instance() => CachedResources.Instantiate<InterceptDamageNode>(ScenePath);
    public static InterceptDamageNode InstantiateAsChild(LowAgeData.Domain.Behaviours.InterceptDamage blueprint, Node parentNode, Effects history, 
        EntityNode parentEntity)
    {
        var behaviour = Instance();
        parentNode.AddChild(behaviour);
        behaviour.History = history;
        behaviour.Parent = parentEntity;
        behaviour.SetBlueprint(blueprint);
        return behaviour;
    }
    
    private LowAgeData.Domain.Behaviours.InterceptDamage Blueprint { get; set; } = null!;

    public void SetBlueprint(LowAgeData.Domain.Behaviours.InterceptDamage blueprint)
    {
        Blueprint = blueprint;
        base.SetBlueprint(blueprint);
    }

    protected override Behaviour CreateBehaviour() => new InterceptDamage(Blueprint);

    private InterceptDamage InterceptDamage => (InterceptDamage)Behaviour;

    /// <inheritdoc cref="LowAgeCore.Behaviours.InterceptDamage.HasMultiplication"/>
    public bool HasMultiplication() => InterceptDamage.HasMultiplication();

    public (int Damage, DamageType DamageType) Resolve(int damage, DamageType damageType, ActorNode from)
    {
        if (InterceptDamage.CanIntercept(damageType) is false)
            return (damage, damageType);

        var (adjustedDamage, adjustedDamageType) = InterceptDamage.GetDamageDealtInstead(damage, damageType,
            AmountNode.StatsAt(History, from, Parent));

        if (InterceptDamage.ConsumeInterception())
            EndBehaviour(true);

        return (adjustedDamage, adjustedDamageType);
    }
}
