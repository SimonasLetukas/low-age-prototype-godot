using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Modifications;

namespace LowAgeCore.Entities;

/// <summary>
/// All stats of an actor (combat stats and attacks) and the rules working on them: healing, absorbing damage with
/// shields then health, armour, attack damage and the vitals of an actor still being built.
/// </summary>
public class ActorStats
{
    public event Action<ActorStat> Updated = delegate { };

    public IList<ActorAttackStat> Attacks { get; }
    public IList<ActorCombatStat> Combat { get; }

    public bool HasHealth => Has(StatType.Health);
    public bool HasShields => Has(StatType.Shields) && Shields?.MaxAmount > 0;
    public ActorCombatStat? Health => Combat.FirstOrDefault(x => x.StatType == StatType.Health);
    public ActorCombatStat? Shields => Combat.FirstOrDefault(x => x.StatType == StatType.Shields);
    public bool HasMeleeArmour => Has(StatType.MeleeArmour);
    public bool HasRangedArmour => Has(StatType.RangedArmour);
    public ActorCombatStat? MeleeArmour => Combat.FirstOrDefault(x => x.StatType == StatType.MeleeArmour);
    public ActorCombatStat? RangedArmour => Combat.FirstOrDefault(x => x.StatType == StatType.RangedArmour);
    public bool HasInitiative => Has(StatType.Initiative);
    public ActorCombatStat? Initiative => Combat.FirstOrDefault(x => x.StatType == StatType.Initiative);
    public bool HasVision => Has(StatType.Vision);
    public ActorCombatStat? Vision => Combat.FirstOrDefault(x => x.StatType == StatType.Vision);
    public bool HasMeleeAttack => Attacks.Any(x => x.IsMelee);
    public bool HasRangedAttack => Attacks.Any(x => x.IsRanged);
    public ActorAttackStat? MeleeAttack => Attacks.FirstOrDefault(x => x.IsMelee);
    public ActorAttackStat? RangedAttack => Attacks.FirstOrDefault(x => x.IsRanged);

    private readonly IList<Stat> _blueprint;

    public ActorStats(IList<Stat> statistics)
    {
        _blueprint = statistics;
        Attacks = statistics
            .OfType<AttackStat>()
            .Select(stat => new ActorAttackStat(stat))
            .ToList();
        Combat = statistics
            .OfType<CombatStat>()
            .Select(stat => new ActorCombatStat(stat))
            .ToList();

        foreach (var attack in Attacks)
            attack.Updated += OnStatUpdated;
        foreach (var stat in Combat)
            stat.Updated += OnStatUpdated;
    }

    public bool Has(StatType statType) => Combat.Any(x => x.StatType.Equals(statType));

    public ActorAttackStat? GetAttack(AttackType attackType) => attackType switch
    {
        _ when attackType.Equals(AttackType.Melee) => MeleeAttack,
        _ when attackType.Equals(AttackType.Ranged) => RangedAttack,
        _ => null,
    };

    /// <summary>
    /// Health and shields of an actor still being built start at 1 (and vision at 1) and grow with the build
    /// progress; an actor without a cost starts at full health and shields.
    /// </summary>
    public void SetStartingVitals(bool isBeingBuilt)
    {
        if (HasHealth)
            Health!.Apply(Change.SetCurrent, isBeingBuilt ? 1 : Health!.MaxAmount);

        if (HasShields)
            Shields!.Apply(Change.SetCurrent, isBeingBuilt ? 1 : Shields!.MaxAmount);

        if (HasVision)
            Vision!.Apply(Change.SetMax, isBeingBuilt ? 1 : Vision!.MaxAmount);
    }

    public void GainCreationProgress(int deltaHealth, int deltaShields)
    {
        Health!.Apply(Change.AddCurrent, deltaHealth);

        if (HasShields)
            Shields!.Apply(Change.AddCurrent, deltaShields);
    }

    /// <summary>
    /// Restores vision to its blueprint maximum once the actor is completed.
    /// </summary>
    public void RestoreBaseVision()
    {
        if (HasVision is false)
            return;

        var baseVision = _blueprint.First(s => s is CombatStat stat
                                               && stat.CombatType.Equals(StatType.Vision)).MaxAmount;
        Vision!.Apply(Change.SetMax, baseVision);
    }

    /// <returns>The amount that could actually be healed (capped by the missing amount), or null when the actor
    /// has no such stat.</returns>
    public int? Heal(int amount, bool isShields)
    {
        var stat = isShields ? Shields : Health;
        if (stat is null)
            return null;

        var potentialHealAmount = (int)Math.Min(amount, stat.MaxAmount - stat.CurrentAmount);

        stat.Apply(Change.AddCurrent, amount);

        return potentialHealAmount;
    }

    public float GetCurrentVitals(bool ignoreShields) => ignoreShields
        ? (Health?.CurrentAmount ?? 0)
        : (Shields?.CurrentAmount ?? 0) + (Health?.CurrentAmount ?? 0);

    /// <summary>
    /// Damage is absorbed by shields first (unless ignored), the rest goes to health.
    /// </summary>
    /// <returns>True when the actor has health and it dropped to 0 or below.</returns>
    public bool AbsorbDamage(int amount, bool ignoreShields)
    {
        if (ignoreShields is false && HasShields && Shields!.CurrentAmount > 0)
        {
            Shields!.Apply(Change.SubtractCurrent, amount);
            if (Shields!.CurrentAmount < 0)
            {
                amount = (int)Shields!.CurrentAmount * -1;
                Shields!.Apply(Change.SetCurrent, 0);
            }
            else
            {
                amount = 0;
            }
        }

        if (HasHealth is false)
            return false;

        Health!.Apply(Change.SubtractCurrent, amount);
        return (int)Health!.CurrentAmount <= 0;
    }

    public (int Damage, bool IsLethal) SimulateDamage(int damage, bool ignoreShields)
    {
        var vitals = ignoreShields
            ? (int)(Health?.CurrentAmount ?? 0)
            : (int)(Health?.CurrentAmount ?? 0) + (int)(Shields?.CurrentAmount ?? 0);
        var isLethal = HasHealth && vitals - damage <= 0;
        return (damage, isLethal);
    }

    /// <summary>
    /// Armour reduces melee and ranged damage, down to a minimum of 1; pure damage and ignored armour don't.
    /// </summary>
    public int ResolveArmour(int damage, DamageType damageType, bool ignoreArmour) => damageType switch
    {
        _ when damage == 0 => 0,

        _ when ignoreArmour || damageType.Equals(DamageType.Pure) => damage,
        _ when damageType.Equals(DamageType.Melee) => Math.Max(damage - (MeleeArmour?.MaxAmount ?? 0), 1),
        _ when damageType.Equals(DamageType.Ranged) => Math.Max(damage - (RangedArmour?.MaxAmount ?? 0), 1),

        _ => 0,
    };

    /// <summary>
    /// Raw damage of an attack against a target with the given attributes (bonus damage applies when the target
    /// has the attack's bonus attribute).
    /// </summary>
    public static int GetAttackDamage(ActorAttackStat attack, IEnumerable<ActorAttribute> targetAttributes)
    {
        var damage = attack.Damage;
        if (attack.HasBonusDamage && targetAttributes.Any(x => x.Equals(attack.BonusTo)))
            damage += attack.BonusDamage;
        return damage;
    }

    private void OnStatUpdated(ActorStat stat) => Updated(stat);
}
