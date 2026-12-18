using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Damages the actor targets: an amount (and a bonus against an attribute) of a damage type, optionally ignoring
/// armour or shields; dealt by the chain's source (or the initiator), or when that is no actor (a doodad) by the actor
/// closest before it in the chain (who made the doodad).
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

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        var sourceEntity = History.SourceEntityOrNull ?? InitiatorEntity;
        if ((sourceEntity as Actor ?? History.ClosestActorBeforeOrNull) is not { } sourceActor)
            return false;

        foreach (var target in FoundTargets)
        {
            if (target is not Actor targetActor || targetActor.Lifecycle.IsBeingDestroyed)
                continue;

            ApplyDamage(sourceActor, targetActor, false);
        }

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
