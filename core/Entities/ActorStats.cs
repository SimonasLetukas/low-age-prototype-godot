using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// All stats of an actor, or those a doodad copied from one (combat stats and attacks), and the rules working on them:
/// healing, absorbing damage with shields then health, armour, attack damage and the vitals of an actor still being
/// built.
/// </summary>
public class ActorStats
{
    public event Action<Stat> Updated = delegate { };

    public IList<AttackStat> Attacks { get; }
    public IList<CombatStat> Combat { get; }

    public bool HasHealth => Has(StatType.Health);
    public bool HasShields => Has(StatType.Shields) && Shields?.MaxAmount > 0;
    public CombatStat? Health => Combat.FirstOrDefault(x => x.StatType == StatType.Health);
    public CombatStat? Shields => Combat.FirstOrDefault(x => x.StatType == StatType.Shields);
    public bool HasMeleeArmour => Has(StatType.MeleeArmour);
    public bool HasRangedArmour => Has(StatType.RangedArmour);
    public CombatStat? MeleeArmour => Combat.FirstOrDefault(x => x.StatType == StatType.MeleeArmour);
    public CombatStat? RangedArmour => Combat.FirstOrDefault(x => x.StatType == StatType.RangedArmour);
    public bool HasInitiative => Has(StatType.Initiative);
    public CombatStat? Initiative => Combat.FirstOrDefault(x => x.StatType == StatType.Initiative);
    public bool HasVision => Has(StatType.Vision);
    public CombatStat? Vision => Combat.FirstOrDefault(x => x.StatType == StatType.Vision);
    public bool HasMeleeAttack => Attacks.Any(x => x.IsMelee);
    public bool HasRangedAttack => Attacks.Any(x => x.IsRanged);
    public AttackStat? MeleeAttack => Attacks.FirstOrDefault(x => x.IsMelee);
    public AttackStat? RangedAttack => Attacks.FirstOrDefault(x => x.IsRanged);

    private readonly IList<Data.Stat> _blueprint;

    public ActorStats(IList<Data.Stat> statistics)
    {
        _blueprint = statistics;
        Attacks = statistics
            .OfType<Data.AttackStat>()
            .Select(stat => new AttackStat(stat))
            .ToList();
        Combat = statistics
            .OfType<Data.CombatStat>()
            .Select(stat => stat.CombatType.Equals(StatType.Movement) ? new MovementStat(stat) : new CombatStat(stat))
            .ToList();

        foreach (var attack in Attacks)
            attack.Updated += OnStatUpdated;
        foreach (var stat in Combat)
            stat.Updated += OnStatUpdated;
    }

    /// <summary>
    /// The stats as they are now (modifications included), on their own from here on: what becomes of these doesn't change
    /// them, and they may be lowered to 0, whatever minimums these have.
    /// </summary>
    public ActorStats Copy()
    {
        var copy = new ActorStats(_blueprint);
        foreach (var (attack, original) in copy.Attacks.Zip(Attacks))
            attack.TakeAmountsOf(original);
        foreach (var (stat, original) in copy.Combat.Zip(Combat))
            stat.TakeAmountsOf(original);
        return copy;
    }

    public bool Has(StatType statType) => Combat.Any(x => x.StatType.Equals(statType));

    public AttackStat? GetAttack(AttackType attackType) => attackType switch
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

        var baseVision = _blueprint.First(s => s is Data.CombatStat stat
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
            var passedToHealth = (int)Math.Max(amount - Shields!.CurrentAmount, 0);
            Shields!.Apply(Change.SubtractCurrent, amount);
            amount = passedToHealth;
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
    public static int GetAttackDamage(AttackStat attack, IEnumerable<ActorAttribute> targetAttributes)
    {
        var damage = attack.Damage;
        if (attack.HasBonusDamage && targetAttributes.Any(x => x.Equals(attack.BonusTo)))
            damage += attack.BonusDamage;
        return damage;
    }

    private void OnStatUpdated(Stat stat) => Updated(stat);
}
