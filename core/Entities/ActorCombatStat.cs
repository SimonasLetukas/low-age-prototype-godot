using System;
using LowAgeCore.Common;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Modifications;

namespace LowAgeCore.Entities;

/// <summary>
/// Runtime value of a <see cref="CombatStat"/> (health, shields, armour, movement, initiative, vision).
/// </summary>
public class ActorCombatStat : ActorStat, IClassFromBlueprint<CombatStat>
{
    public StatType StatType { get; }

    public new CombatStat Blueprint { get; }

    public ActorCombatStat(CombatStat blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
        StatType = blueprint.CombatType;
    }

    public override void Apply(Change what, float amount) => Apply(
        new StatModification(what, amount, Blueprint.CombatType),
        true);

    public override void Apply(Modification modification, bool applyToBaseValue)
    {
        if (modification is not StatModification statModification
            || statModification.StatType.Equals(Blueprint.CombatType) is false)
            return;

        if (applyToBaseValue)
        {
            var (newAmount, newMax) = GetUpdated(statModification.Change, statModification.Amount,
                BaseCurrentAmount, BaseMaxAmount);
            BaseCurrentAmount = Blueprint.AllowsOverflow ? newAmount : Math.Min(newAmount, newMax);
            BaseMaxAmount = newMax;
        }
        else
        {
            Modifications.Add(statModification);
        }

        base.Apply(modification, applyToBaseValue);
    }

    public override void Remove(Modification modification)
    {
        if (modification is not StatModification statModification
            || statModification.StatType.Equals(Blueprint.CombatType) is false)
            return;

        Modifications.Remove(statModification);

        base.Remove(modification);
    }
}
