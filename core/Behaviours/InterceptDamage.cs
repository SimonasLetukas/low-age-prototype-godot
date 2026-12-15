using System;
using System.Linq;

namespace LowAgeCore;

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

    /// <param name="statsAt">Stats of the actor at an amount multiplier's target location (see <see cref="Amount"/>).
    /// </param>
    public (int Damage, DamageType DamageType) GetDamageDealtInstead(int damage, DamageType damageType,
        Func<Location, ActorStats?> statsAt)
    {
        var amountDealtInstead = Blueprint.AmountDealtInstead;
        if (amountDealtInstead is null)
            return (damage, damageType);

        var adjustedDamage = (int)Math.Round(new Amount(amountDealtInstead).Resolve(damage, statsAt));
        var adjustedDamageType = Blueprint.DamageTypeDealtInstead ?? damageType;

        return (adjustedDamage, adjustedDamageType);
    }

    /// <summary>
    /// Intercepts damage of the owner (the entity this behaviour is on) from an attacker: replaces it with the amount
    /// and type dealt instead, and requests the end of the behaviour after its last interception (not in a preview,
    /// whose caller gives the interceptions back).
    /// </summary>
    public (int Damage, DamageType DamageType) Resolve(int damage, DamageType damageType, Actor from, Entity owner,
        bool isSimulation = false)
    {
        if (CanIntercept(damageType) is false)
            return (damage, damageType);

        // The chain is only needed when an amount multiplies an actor's vitals.
        var (adjustedDamage, adjustedDamageType) = GetDamageDealtInstead(damage, damageType,
            location => History!.StatsAt(from, owner)(location));

        if (ConsumeInterception() && isSimulation is false)
            End(true);

        return (adjustedDamage, adjustedDamageType);
    }

    /// <summary>Gives back the interceptions a preview used.</summary>
    public void RestoreInterceptionsLeft(int interceptionsLeft) => InterceptionsLeft = interceptionsLeft;

    /// <returns>True when this was the last interception, so the behaviour has to end.</returns>
    public bool ConsumeInterception()
    {
        InterceptionsLeft--;
        return InterceptionsLeft == 0;
    }
}
