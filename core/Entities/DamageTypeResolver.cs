using System;
using LowAgeData.Domain.Common;

namespace LowAgeCore.Entities;

public static class DamageTypeResolver
{
    /// <summary>
    /// Resolves the various <see cref="DamageType"/> values into the 3 main ones: <see cref="DamageType.Melee"/>,
    /// <see cref="DamageType.Ranged"/> or <see cref="DamageType.Pure"/>, updating the damage amount accordingly.
    /// </summary>
    /// <param name="sourceAttackDamage">Attack damage of the damage source; only called when the type needs it
    /// (it may have side effects, e.g. raising damage notifications).</param>
    /// <param name="targetAttackDamage">Attack damage of the target itself; only called when the type needs it.</param>
    public static (int Amount, DamageType Type) Resolve(int damage, DamageType type,
        Func<AttackType, int> sourceAttackDamage, Func<AttackType, int> targetAttackDamage) => type switch
    {
        _ when type.Equals(DamageType.Melee) => (damage, DamageType.Melee),
        _ when type.Equals(DamageType.Ranged) => (damage, DamageType.Ranged),
        _ when type.Equals(DamageType.Pure) => (damage, DamageType.Pure),

        _ when type.Equals(DamageType.CurrentMelee) =>
            (damage + sourceAttackDamage(AttackType.Melee), DamageType.Melee),
        _ when type.Equals(DamageType.CurrentRanged) =>
            (damage + sourceAttackDamage(AttackType.Ranged), DamageType.Ranged),

        _ when type.Equals(DamageType.OverrideMelee) =>
            (sourceAttackDamage(AttackType.Melee), DamageType.Melee),
        _ when type.Equals(DamageType.OverrideRanged) =>
            (sourceAttackDamage(AttackType.Ranged), DamageType.Ranged),

        _ when type.Equals(DamageType.TargetMelee) =>
            (targetAttackDamage(AttackType.Melee), DamageType.Melee),
        _ when type.Equals(DamageType.TargetRanged) =>
            (targetAttackDamage(AttackType.Ranged), DamageType.Ranged),

        _ => (0, DamageType.Pure),
    };
}
