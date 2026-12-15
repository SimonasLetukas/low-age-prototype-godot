using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Heals the health or shields of the actor targets by a flat amount.
/// </summary>
public class Heal : Effect, IClassFromBlueprint<Data.Heal>
{
    public new Data.Heal Blueprint { get; }

    public Heal(Data.Heal blueprint, EffectChain history, IList<ITarget> initialTargets,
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
            if (target is not Actor actor)
                continue;

            Context.Host.Heal(actor, Blueprint.Amount.Flat, Blueprint.StatType.Equals(StatType.Shields));
        }

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
