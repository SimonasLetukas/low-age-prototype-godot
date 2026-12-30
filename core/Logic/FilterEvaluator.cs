using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Applies data filters (groups with include/exclude and all/any, attributes, entity types, factions, flags) to
/// targets. An entity standing for an actor when aimed at (<see cref="Entity.AimedAt"/>, e.g. Pyre's cargo) is judged as
/// that actor, so it passes where the actor would (the target found stays the entity itself); a doodad standing in as a
/// unit or structure (<see cref="Doodad.StandsIn"/>) passes as one, with the attributes and faction of its creator.
/// </summary>
public static class FilterEvaluator
{
    public static IEnumerable<ITarget> Apply(
        IEnumerable<ITarget> items,
        IEnumerable<IFilterItem> filters,
        FilterContext context)
    {
        var root = new FilterGroup(
            Policy.Include,
            Quantifier.All,
            filters.ToList());

        return items.Where(e => Evaluate(root, JudgedAs(e), context));
    }

    /// <summary>
    /// Whether a single target passes all the filters.
    /// </summary>
    public static bool Matches(ITarget item, IEnumerable<IFilterItem> filters, FilterContext context)
        => Evaluate(new FilterGroup(Policy.Include, Quantifier.All, filters.ToList()), JudgedAs(item), context);

    private static ITarget JudgedAs(ITarget item) => item is Entity entity ? entity.AimedAt : item;

    private static bool Evaluate(
        IFilterItem filter,
        ITarget item,
        FilterContext context) => filter switch
    {
        FilterGroup group => EvaluateGroup(group, item, context),
        SpecificCombatAttribute attr => item is Entity { Vitals: { } vitals } && vitals.Attributes.Contains(attr.Value),
        SpecificEntity entityId => item is Entity entity && entity.Blueprint.Id == entityId.Value,
        SpecificFaction factionId => item is Entity entity && factionId.Value.Equals(entity.OriginalFaction),
        SpecificFlag flag => EvaluateFlag(flag.Value, item, context),
        _ => throw new NotSupportedException($"Unknown {nameof(IFilterItem)} type {filter.GetType()}")
    };

    private static bool EvaluateGroup(
        FilterGroup group,
        ITarget item,
        FilterContext context)
    {
        var results = group.Filters
            .Select(filter => Evaluate(filter, item, context));

        var aggregated = group.Quantifier switch
        {
            Quantifier.All => results.All(r => r),
            Quantifier.Any => results.Any(r => r),
            _ => throw new NotSupportedException($"Unknown {nameof(Quantifier)} type {group.Quantifier}")
        };

        return group.Policy switch
        {
            Policy.Include => aggregated,
            Policy.Exclude => aggregated is false,
            _ => throw new NotSupportedException($"Unknown {nameof(Policy)} type {group.Policy}")
        };
    }

    private static bool EvaluateFlag(
        FilterFlag flag,
        ITarget item,
        FilterContext context) => flag switch
    {
        _ when flag.Equals(FilterFlag.Origin) => item is Entity entity 
                                                 && (context.Chain.OriginEntityOrNull?.Equals(entity) ?? false),
        
        _ when flag.Equals(FilterFlag.Source) => item is Entity entity 
                                                 && (context.Chain.SourceEntityOrNull?.Equals(entity) ?? false),
        
        _ when flag.Equals(FilterFlag.Self) => item is Entity entity 
                                               && entity.Equals(context.Initiator),
        
        _ when flag.Equals(FilterFlag.Player) => item is Entity entity 
                                                 && entity.Player.Equals(context.InitiatorPlayer),
        
        _ when flag.Equals(FilterFlag.Ally) => item is Entity entity 
                                               && entity.Player.Team.IsAllyTo(context.InitiatorPlayer.Team) 
                                               && entity.Player.Equals(context.InitiatorPlayer) is false,
        
        _ when flag.Equals(FilterFlag.Enemy) => item is Entity entity 
                                                && entity.Player.Team.IsEnemyTo(context.InitiatorPlayer.Team),
        
        _ when flag.Equals(FilterFlag.Unit) => item is Entity { CountsAsUnit: true },
        
        _ when flag.Equals(FilterFlag.Structure) => item is Entity { CountsAsStructure: true },
        
        _ => throw new NotSupportedException($"Unknown {nameof(FilterFlag)} type {flag}")
    };
}