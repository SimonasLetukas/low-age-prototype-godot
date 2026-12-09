using System;
using LowAgeCore.Entities;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Flags;
using Data = LowAgeData.Domain.Common;

namespace LowAgeCore.Common;

/// <summary>
/// Resolves a <see cref="Data.Amount"/> (e.g. of damage): a flat value plus an optional multiplier of the inherited
/// amount, or of an actor's health, vitals, missing health or missing vitals.
/// </summary>
public class Amount : IClassFromBlueprint<Data.Amount>
{
    public Data.Amount Blueprint { get; }

    public Amount(Data.Amount blueprint)
    {
        Blueprint = blueprint;
    }

    /// <param name="currentAmount">The inherited amount, multiplied when the multiplier targets
    /// <see cref="Location.Inherited"/>.</param>
    /// <param name="statsAt">Stats of the actor at the multiplier's target location, or null when there is none.
    /// Only called when the multiplier needs it.</param>
    public float Resolve(float currentAmount, Func<Location, ActorStats?> statsAt)
    {
        var flat = Blueprint.Flat;
        var multiplied = GetMultiplied(currentAmount, statsAt);
        return flat + multiplied;
    }

    private float GetMultiplied(float currentAmount, Func<Location, ActorStats?> statsAt)
    {
        if (Blueprint.Multiplier is null)
            return 0;

        var target = Blueprint.MultiplyTarget;
        if (target.Equals(Location.Inherited))
            return currentAmount * Blueprint.Multiplier.Value;

        var stats = statsAt(target);
        var multiplierOf = Blueprint.MultiplierOf;
        if (stats is null || multiplierOf is null)
            return 0;

        var baseValue = multiplierOf switch
        {
            _ when multiplierOf.Equals(AmountMultiplyOfFlag.Health) => (stats.Health?.CurrentAmount ?? 0),

            _ when multiplierOf.Equals(AmountMultiplyOfFlag.Vitals)
                => (stats.Health?.CurrentAmount ?? 0) + (stats.Shields?.CurrentAmount ?? 0),

            _ when multiplierOf.Equals(AmountMultiplyOfFlag.MissingHealth)
                => (stats.Health?.MaxAmount ?? 0) - (stats.Health?.CurrentAmount ?? 0),

            _ when multiplierOf.Equals(AmountMultiplyOfFlag.MissingVitals)
                => ((stats.Health?.MaxAmount ?? 0) + (stats.Shields?.MaxAmount ?? 0)) -
                   ((stats.Health?.CurrentAmount ?? 0) + (stats.Shields?.CurrentAmount ?? 0)),

            _ => 0
        };

        return baseValue * Blueprint.Multiplier.Value;
    }
}
