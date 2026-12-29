using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Runtime value of an <see cref="Data.AttackStat"/>: damage (max amount), distances and bonus damage, each modifiable,
/// and the flags its modifications give it (<see cref="AttackModificationFlag"/>).
/// </summary>
public class AttackStat : Stat, IClassFromBlueprint<Data.AttackStat>
{
    public string DisplayName => Blueprint.DisplayName;
    public bool IsMelee => Blueprint.AttackType.Equals(AttackType.Melee);
    public bool IsRanged => Blueprint.AttackType.Equals(AttackType.Ranged);
    public int MinimumDistance => GetModified(_baseMinimumDistance, _baseMinimumDistance, Modifications
            .Where(m => m is AttackModification a && a.Attribute.Equals(AttackAttribute.MinDistance)))
        .NewMax;
    /// <summary>Never below the minimum distance: an attack always reaches something.</summary>
    public int MaximumDistance => Math.Max(MinimumDistance, 
        GetModified(_baseMaximumDistance, _baseMaximumDistance, Modifications
                .Where(m => m is AttackModification a && a.Attribute.Equals(AttackAttribute.MaxDistance)))
            .NewMax);

    public int Damage => Math.Max(MaxAmount, 1);
    public bool HasBonusDamage => BonusTo is not null && BonusDamage > 0;
    public ActorAttribute? BonusTo { get; }
    public int BonusDamage => GetModified(_baseBonusDamage, _baseBonusDamage, Modifications
            .Where(m => m is AttackModification a && a.Attribute.Equals(AttackAttribute.BonusAmount)))
        .NewMax;

    /// <summary>
    /// Whether the attack ignores its target's armour against it: a modification of it carries
    /// <see cref="AttackModificationFlag.IgnoreArmour"/>, for as long as the modification lasts (for good when applied
    /// to the base value).
    /// </summary>
    public bool IgnoresArmour => Has(AttackModificationFlag.IgnoreArmour);

    public new Data.AttackStat Blueprint { get; }

    private int _baseMinimumDistance;
    private int _baseMaximumDistance;
    private int _baseBonusDamage;
    private readonly List<AttackModificationFlag> _baseFlags = [];

    public AttackStat(Data.AttackStat blueprint) : base(blueprint)
    {
        Blueprint = blueprint;

        BonusTo = blueprint.BonusTo;

        _baseMinimumDistance = blueprint.MinimumDistance;
        _baseMaximumDistance = blueprint.MaximumDistance;
        _baseBonusDamage = blueprint.BonusAmount;
    }

    /// <inheritdoc/>
    /// <remarks>Its distances, bonus damage and flags too.</remarks>
    public override void TakeAmountsOf(Stat other)
    {
        base.TakeAmountsOf(other);
        if (other is not AttackStat attack)
            return;

        _baseMinimumDistance = attack.MinimumDistance;
        _baseMaximumDistance = attack.MaximumDistance;
        _baseBonusDamage = attack.BonusDamage;
        _baseFlags.AddRange(attack._baseFlags);
        _baseFlags.AddRange(attack.Modifications.OfType<AttackModification>()
            .SelectMany(modification => modification.ModificationFlags));
    }

    public override void Apply(Change what, float amount) => Apply(
        new AttackModification(what, amount, Blueprint.AttackType, AttackAttribute.MaxAmount),
        true);

    public override void Apply(Modification modification, bool applyToBaseValue)
    {
        if (modification is not AttackModification attackModification
            || attackModification.AttackType.Equals(Blueprint.AttackType) is false)
            return;

        if (applyToBaseValue)
        {
            _baseFlags.AddRange(attackModification.ModificationFlags);
            switch (attackModification.Attribute)
            {
                case var _ when attackModification.Attribute.Equals(AttackAttribute.MaxAmount):
                    var (_, newMax) = GetUpdated(attackModification.Change, attackModification.Amount,
                        BaseCurrentAmount, BaseMaxAmount);
                    BaseCurrentAmount = newMax;
                    BaseMaxAmount = newMax;
                    break;

                case var _ when attackModification.Attribute.Equals(AttackAttribute.MinDistance):
                    var (_, newMinDistance) = GetUpdated(attackModification.Change, attackModification.Amount,
                        _baseMinimumDistance, _baseMinimumDistance);
                    _baseMinimumDistance = newMinDistance;
                    break;

                case var _ when attackModification.Attribute.Equals(AttackAttribute.MaxDistance):
                    var (_, newMaxDistance) = GetUpdated(attackModification.Change, attackModification.Amount,
                        _baseMaximumDistance, _baseMaximumDistance);
                    _baseMaximumDistance = Math.Max(newMaxDistance, _baseMinimumDistance);
                    break;

                case var _ when attackModification.Attribute.Equals(AttackAttribute.BonusAmount):
                    var (_, newBonusDamage) = GetUpdated(attackModification.Change, attackModification.Amount,
                        _baseBonusDamage, _baseBonusDamage);
                    _baseBonusDamage = newBonusDamage;
                    break;
            }
        }
        else
        {
            Modifications.Add(attackModification);
        }

        base.Apply(modification, applyToBaseValue);
    }

    public override void Remove(Modification modification)
    {
        if (modification is not AttackModification attackModification
            || attackModification.AttackType.Equals(Blueprint.AttackType) is false)
            return;

        Modifications.Remove(attackModification);

        base.Remove(modification);
    }

    private bool Has(AttackModificationFlag flag) => _baseFlags.Contains(flag)
        || Modifications.OfType<AttackModification>().Any(modification => modification.ModificationFlags.Contains(flag));

    protected override float GetCurrent() => GetMax();

    protected override int GetMax()
    {
        var modifications = Modifications.Where(m => m is AttackModification a
                                                     && a.Attribute.Equals(AttackAttribute.MaxAmount));

        return GetModified(BaseCurrentAmount, BaseMaxAmount, modifications).NewMax;
    }
}
