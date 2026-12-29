using System;

namespace LowAgeCore;

/// <summary>
/// Runtime value of a <see cref="Data.CombatStat"/> (health, shields, armour, movement, initiative, vision). Never
/// below the blueprint's minimum, neither lastingly nor with temporary modifications; one that took another's amounts
/// (<see cref="TakeAmountsOf"/>) has none but 0, as the minimum is there for the actor whose stat it is.
/// </summary>
public class CombatStat : Stat, IClassFromBlueprint<Data.CombatStat>
{
    public StatType StatType { get; }

    public new Data.CombatStat Blueprint { get; }

    private int _minimum;

    /// <summary>The least its lasting current amount can become.</summary>
    protected virtual float LeastLastingAmount => _minimum;

    public CombatStat(Data.CombatStat blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
        StatType = blueprint.CombatType;
        _minimum = blueprint.MinAmount;
    }

    /// <inheritdoc/>
    public override void TakeAmountsOf(Stat other)
    {
        base.TakeAmountsOf(other);
        _minimum = 0;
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
            BaseMaxAmount = Math.Max(newMax, _minimum);
            BaseCurrentAmount = Math.Max(Blueprint.AllowsOverflow ? newAmount : Math.Min(newAmount, BaseMaxAmount),
                LeastLastingAmount);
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

    protected override float GetCurrent() => Math.Max(base.GetCurrent(), _minimum);

    protected override int GetMax() => Math.Max(base.GetMax(), _minimum);
}
