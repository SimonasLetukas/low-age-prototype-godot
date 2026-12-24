using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Adds behaviours to the entity targets, continuing this chain. A tether among them has rules of its own, validated
/// with the effect's validators, so a tether that can't take hold refuses the whole application
/// (<see cref="Movement.CanTether"/>); starting out of its leash, the one coming comes first (<see cref="Movement.JoinTether"/>).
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

            foreach (var (tether, source) in Tethers(entity))
                Context.Host.JoinTether(tether, entity, source);

            Context.Host.AddBehaviours(entity, Blueprint.BehavioursToApply, History);
        }

        return true;
    }

    protected override ValidationResult ValidateOwnRules()
    {
        foreach (var target in FoundTargets)
        {
            if (target is not Entity entity)
                continue;

            foreach (var (tether, source) in Tethers(entity))
            {
                var result = Context.Host.CanTether(tether, entity, source);
                if (result.IsValid is false)
                    return result;
            }
        }

        return ValidationResult.Valid;
    }

    /// <summary>The tethers it applies to the entity, each with the source it would find there.</summary>
    private IEnumerable<(Data.Tether Tether, Entity Source)> Tethers(Entity owner)
    {
        var applied = new AppliedEffectChain(History);
        foreach (var tether in Context.Content.Behaviours.OfType<Data.Tether>()
                     .Where(behaviour => Blueprint.BehavioursToApply.Contains(behaviour.Id)))
        {
            if (Tether.SourceFrom(tether, applied, owner) is { } source)
                yield return (tether, source);
        }
    }

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
