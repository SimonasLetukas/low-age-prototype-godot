using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Damages the actors a hit on each target reaches (<see cref="Entity.HitReaches"/>: an actor itself and those its
/// tethers share damage with, in that order, a doodad's actor), each as if hit itself: an amount (and a bonus against an
/// attribute) of a damage type, optionally ignoring armour or shields; dealt by the chain's source (or the initiator), or
/// when that is no actor (a doodad) by the actor closest before it in the chain (who made the doodad), with the stats the
/// doodad copied, if it did (<see cref="Doodad.Stats"/>). A hit of an area
/// (<see cref="Data.Damage.AreaOfEffect"/>) hurts each actor once over the area's runs and is shared as each tether says;
/// a hit dealt by what an area's lingering effect left is its target's own (<see cref="EffectChain.LeftByAreaOfEffect"/>);
/// an area set off by an attack's ammunition counts the actors the attack's own hit reached as reached
/// (<see cref="EffectChain.ReachedByAttack"/>).
/// </summary>
public class Damage : Effect, IClassFromBlueprint<Data.Damage>
{
    public new Data.Damage Blueprint { get; }

    public Damage(Data.Damage blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    /// <returns>The damage applied (in a simulation: that would be applied).</returns>
    public int ApplyDamage(Actor source, Actor target, bool isSimulation)
    {
        var statsAt = History.StatsAt(InitiatorEntity, target);
        var damage = (int)Math.Floor(new Amount(Blueprint.Amount).Resolve(0, statsAt));
        var bonusDamage = (int)Math.Floor(new Amount(Blueprint.BonusAmount).Resolve(0, statsAt));
        var applyBonus = Blueprint.BonusTo is not null
                         && target.Attributes.Any(x => x.Equals(Blueprint.BonusTo));
        var finalDamage = applyBonus ? damage + bonusDamage : damage;

        var (appliedDamage, _) = Context.Host.ReceiveDamage(target, source, finalDamage, Blueprint.DamageType,
            Blueprint.IgnoresArmour, Blueprint.IgnoresShield, isSimulation, (DealtBySource as Doodad)?.Stats);

        return appliedDamage;
    }

    /// <summary>In a dry run, it records the damage it would do.</summary>
    public override bool ActsInDryRun => true;

    /// <summary>
    /// The actor dealing its damage: the chain's source (or the initiator), or when that is no actor (a doodad) the
    /// actor closest before it in the chain; none when there is no such actor.
    /// </summary>
    private Actor? DealtBy => DealtBySource as Actor ?? History.ClosestActorBeforeOrNull;

    private Entity? DealtBySource => History.SourceEntityOrNull ?? InitiatorEntity;

    public override bool Execute() => Execute(new HashSet<Actor>());

    /// <summary>
    /// Damages the actors the targets' hits reach (in a dry run, records what it would do). The record holds the actors
    /// it damaged: a single hit skips a target whose actor it already damaged (e.g. a search finding an actor and a doodad
    /// standing for it), an area's skips every actor it already reached (<see cref="DamageSharing"/>).
    /// </summary>
    public override bool Execute(ISet<Actor> areaReached)
    {
        if (IsValidated is false)
            return false;

        if (DealtBy is not { } sourceActor)
            return false;

        var dryRun = History.DryRun;
        var isArea = Blueprint.AreaOfEffect;
        if (isArea && History.ReachedByAttack is { } reachedByAttack)
            areaReached.UnionWith(reachedByAttack);
        var isShared = History.LeftByAreaOfEffect is false;
        foreach (var target in FoundTargets)
        {
            if (target is not Entity { TakesDamageAs: { } targetActor } entity || IsSpared(targetActor, dryRun)
                || (isArea is false && areaReached.Add(targetActor) is false))
                continue;

            IReadOnlyList<Actor> reached = isShared
                ? entity.HitReaches(isArea ? areaReached : null)
                : isArea is false || areaReached.Add(targetActor) ? [targetActor] : [];
            foreach (var actor in reached.Where(actor => IsSpared(actor, dryRun) is false))
            {
                if (dryRun is null)
                    ApplyDamage(sourceActor, actor, false);
                else
                {
                    dryRun.Hitting(actor);
                    dryRun.Damaged(actor, ApplyDamage(sourceActor, actor, true));
                }
            }
        }

        return true;
    }

    private static bool IsSpared(Actor actor, DryRun? dryRun)
        => actor.Lifecycle.IsBeingDestroyed || dryRun?.IsDestroyed(actor) is true;

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
