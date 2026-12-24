using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Damages the targets as the actors that take their damage (<see cref="Entity.TakesDamageAs"/>: an actor itself, or the
/// actor a doodad shares damage with), each once: an amount (and a bonus against an attribute) of a damage type,
/// optionally ignoring armour or shields; dealt by the chain's source (or the initiator), or when that is no actor (a
/// doodad) by the actor closest before it in the chain (who made the doodad).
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
            Blueprint.IgnoresArmour, Blueprint.IgnoresShield, isSimulation);

        return appliedDamage;
    }

    /// <summary>In a dry run, it records the damage it would do.</summary>
    public override bool ActsInDryRun => true;

    public override bool Execute() => Execute(new HashSet<Actor>());

    /// <summary>
    /// Damages the actors that take the targets' damage (in a dry run, records what it would do), except those already
    /// damaged (e.g. by the same effect of a
    /// search on another of its targets: a doodad sharing damage with an actor it also found); adds those it damaged.
    /// </summary>
    public bool Execute(ISet<Actor> alreadyDamaged)
    {
        if (IsValidated is false)
            return false;

        var sourceEntity = History.SourceEntityOrNull ?? InitiatorEntity;
        if ((sourceEntity as Actor ?? History.ClosestActorBeforeOrNull) is not { } sourceActor)
            return false;

        var dryRun = History.DryRun;
        foreach (var target in FoundTargets)
        {
            if (target is not Entity { TakesDamageAs: { } targetActor } || targetActor.Lifecycle.IsBeingDestroyed 
                || dryRun?.IsDestroyed(targetActor) is true || alreadyDamaged.Add(targetActor) is false)
                continue;

            if (dryRun is null)
                ApplyDamage(sourceActor, targetActor, false);
            else
            {
                dryRun.Hitting(targetActor);
                dryRun.Damaged(targetActor, ApplyDamage(sourceActor, targetActor, true));
            }
        }

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
