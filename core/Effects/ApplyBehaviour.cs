using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Adds behaviours to the entity targets, continuing this chain.
/// </summary>
public class ApplyBehaviour : Effect, IClassFromBlueprint<Data.ApplyBehaviour>
{
    public new Data.ApplyBehaviour Blueprint { get; }

    public ApplyBehaviour(Data.ApplyBehaviour blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        foreach (var target in FoundTargets)
        {
            if (target is not Entity entity)
                continue;

            Context.Host.AddBehaviours(entity, Blueprint.BehavioursToApply, History);
        }

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
