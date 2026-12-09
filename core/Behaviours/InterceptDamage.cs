using System;
using System.Linq;
using LowAgeCore.Common;
using LowAgeCore.Entities;
using LowAgeData.Domain.Common;
using Data = LowAgeData.Domain.Behaviours;

namespace LowAgeCore.Behaviours;

/// <summary>
/// Intercepts damage of the given types a limited number of times, optionally replacing it with another amount and
/// type. The behaviour ends once it has no interceptions left.
/// </summary>
public class InterceptDamage : Behaviour, IClassFromBlueprint<Data.InterceptDamage>
{
    public new Data.InterceptDamage Blueprint { get; }
    public int InterceptionsLeft { get; private set; }

    public InterceptDamage(Data.InterceptDamage blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
        InterceptionsLeft = blueprint.NumberOfInterceptions;
    }

    /// <summary>
    /// Interceptions with multiplied amounts are resolved after the others.
    /// </summary>
    public bool HasMultiplication() => Blueprint.AmountDealtInstead?.Multiplier is not null
                                       || Blueprint.AmountShared?.Multiplier is not null;

    public bool CanIntercept(DamageType damageType)
    {
        if (Blueprint.InterceptedDamageTypes.Any(t => t.Equals(damageType)) is false)
            return false;

        if (InterceptionsLeft == 0)
            return false;

        return true;
    }

    /// <param name="statsAt">Stats of the actor at an amount multiplier's target location (see <see cref="Common.Amount"/>).
    /// </param>
    public (int Damage, DamageType DamageType) GetDamageDealtInstead(int damage, DamageType damageType,
        Func<Location, ActorStats?> statsAt)
    {
        var amountDealtInstead = Blueprint.AmountDealtInstead;
        if (amountDealtInstead is null)
            return (damage, damageType);

        var adjustedDamage = (int)Math.Round(new Common.Amount(amountDealtInstead).Resolve(damage, statsAt));
        var adjustedDamageType = Blueprint.DamageTypeDealtInstead ?? damageType;

        return (adjustedDamage, adjustedDamageType);
    }

    /// <returns>True when this was the last interception, so the behaviour has to end.</returns>
    public bool ConsumeInterception()
    {
        InterceptionsLeft--;
        return InterceptionsLeft == 0;
    }
}
