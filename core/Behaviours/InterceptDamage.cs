using System;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Intercepts damage of the given types a limited number of times, optionally replacing it with another amount and
/// type, or sharing an amount of it as it comes in with who applied it (<see cref="Data.InterceptDamage.ShareWith"/>): an
/// odd point goes to who takes the share (decided), the damage itself reduced by it when the data says so. With nobody to
/// take it (gone, or its owner itself), nothing is shared nor reduced. The behaviour ends once it has no interceptions
/// left.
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
    /// and type dealt instead, tells the share somebody else takes, and requests the end of the behaviour after its last
    /// interception (not in a preview, whose caller gives the interceptions back).
    /// </summary>
    /// <param name="sharesOn">Whether it may be shared: not when it is a share itself (then an interception that only
    /// shares leaves it alone).</param>
    public (int Damage, DamageType DamageType, Share? Share) Resolve(int damage, DamageType damageType, Actor from,
        Entity owner, bool sharesOn = true, bool isSimulation = false)
    {
        var sharesWith = sharesOn ? SharesWith(owner) : null;
        if (CanIntercept(damageType) is false
            || (Blueprint.ShareWith is not null && sharesWith is null && Blueprint.AmountDealtInstead is null))
            return (damage, damageType, null);

        // The chain is only needed when an amount multiplies an actor's vitals.
        var statsAt = (Location location) => Applied!.StatsAt(from, owner)(location);
        var (adjustedDamage, adjustedDamageType) = GetDamageDealtInstead(damage, damageType, statsAt);

        Share? share = null;
        if (sharesWith is not null && Blueprint.AmountShared is { } amountShared)
        {
            // Rounded first, so that a multiplier a float can't hold exactly doesn't make a whole amount a point more
            var shared = (int)Math.Ceiling(Math.Round(new Amount(amountShared).Resolve(damage, statsAt), 3));
            if (Blueprint.ReduceByTheSharedAmount)
            {
                shared = Math.Min(shared, damage);
                adjustedDamage = Math.Max(0, adjustedDamage - shared);
            }

            if (shared > 0)
                share = new Share(sharesWith, shared, Blueprint.DamageTypeShared ?? damageType);
        }

        if (ConsumeInterception() && isSimulation is false)
            End(true);

        return (adjustedDamage, adjustedDamageType, share);
    }

    /// <summary>
    /// Who takes a share of the owner's damage: someone else in the game who can be hurt, or whom damage done to it hurts
    /// (<see cref="Entity.TakesDamageAs"/>).
    /// </summary>
    private Entity? SharesWith(Entity owner)
    {
        var with = Blueprint.ShareWith is { } location
            ? location.Equals(Location.Origin) ? Applied?.OriginEntityOrNull : Applied?.SourceEntityOrNull
            : null;
        return with?.TakesDamageAs is { Lifecycle.IsBeingDestroyed: false } takesIt && takesIt.Equals(owner) is false
            ? takesIt
            : null;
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
