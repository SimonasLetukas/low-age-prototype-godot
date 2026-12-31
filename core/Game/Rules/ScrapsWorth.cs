using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// What things count in Scraps, to compare what players have (for metrics, not a rule of the game): what somebody sells
/// (<see cref="Data.Build"/>) its price, a unit nobody sells what units of its vitals and damage cost on average.
/// </summary>
public sealed class ScrapsWorth
{
    private readonly Dictionary<EntityId, int> _prices;
    private readonly HashSet<EntityId> _makers;

    /// <summary>What a fighter costs for each of its <see cref="WeightOf"/>, over all that are sold.</summary>
    private readonly float _scrapsForWeight;

    public ScrapsWorth(Data.Blueprint content)
    {
        var builds = content.Abilities.OfType<Data.Build>().ToList();
        _prices = builds.SelectMany(build => build.Selection).GroupBy(item => item.Name).ToDictionary(items => items.Key,
            items => items.First().Cost.Where(payment => payment.Resource.Equals(ResourceId.Scraps)).Sum(payment => payment.Amount));

        var making = builds.Select(build => build.Id).ToHashSet();
        _makers = content.Entities.Units.Where(unit => unit.Abilities.Any(making.Contains)).Select(unit => unit.Id).ToHashSet<EntityId>();
        var sold = content.Entities.Units.Where(unit => _makers.Contains(unit.Id) is false && _prices.ContainsKey(unit.Id)).ToList();
        _scrapsForWeight = sold.Count == 0 ? 0 : sold.Sum(unit => _prices[unit.Id]) / sold.Sum(WeightOf);
    }

    /// <summary>None when nobody sells it.</summary>
    public int? PriceOf(EntityId entity) => _prices.TryGetValue(entity, out var price) ? price : null;

    /// <summary>A unit that makes nothing (a unit that does works instead of fighting).</summary>
    public bool IsFighter(Actor actor) => actor is Unit && _makers.Contains(actor.Blueprint.Id) is false;

    /// <summary>What it counts unhurt.</summary>
    public float WholeWorthOf(Entity entity) => PriceOf(entity.Blueprint.Id) is { } price ? price
        : entity.Blueprint is Data.Unit unit ? WeightOf(unit) * _scrapsForWeight : 0;

    /// <summary>What a fighter counts, less when hurt; nothing for anyone else.</summary>
    public float WorthInAFight(Actor actor) => IsFighter(actor)
        ? WholeWorthOf(actor) * Vitals(actor.Stats.Health?.CurrentAmount, actor.Stats.Shields?.CurrentAmount)
          / Math.Max(1, Vitals(actor.Stats.Health?.MaxAmount, actor.Stats.Shields?.MaxAmount))
        : 0;

    private static float Vitals(float? health, float? shields) => (health ?? 0) + (shields ?? 0);

    /// <summary>What it withstands and what it deals, in one number.</summary>
    private static float WeightOf(Data.Unit unit)
    {
        var vitals = unit.Statistics.OfType<Data.CombatStat>()
            .Where(stat => stat.CombatType.Equals(StatType.Health) || stat.CombatType.Equals(StatType.Shields)).Sum(stat => stat.MaxAmount);
        var damage = unit.Statistics.OfType<Data.AttackStat>().Select(attack => attack.MaxAmount).DefaultIfEmpty(0).Max();
        return MathF.Sqrt(Math.Max(1, vitals) * Math.Max(1, damage));
    }
}
