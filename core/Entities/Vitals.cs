using LowAgeCommon.Extensions;

namespace LowAgeCore;

/// <summary>
/// How an entity that can be hurt is hurt and healed: the one pipeline every damage goes through (its type resolved, the
/// owner's interceptions, armour, shields then health, the owner destroyed when its health is gone) and its previews.
/// Every actor has one (<see cref="Entity.Vitals"/>).
/// </summary>
/// <param name="owner">Whose damage and healing this is; it has stats.</param>
/// <param name="attributes">What attacks and effects judge their bonus damage on.</param>
public sealed class Vitals(Entity owner, IList<ActorAttribute> attributes)
{
    private readonly ActorStats _stats = owner.Stats!;

    /// <summary>What attacks and effects judge their bonus damage on.</summary>
    public IList<ActorAttribute> Attributes => attributes;

    /// <summary>Raw damage (after type resolution and interception, before armour) the entity received.</summary>
    public event Action<Entity, Actor, int, DamageType> RawDamageDone = delegate { };

    /// <summary>Damage the entity received, capped at its remaining vitals.</summary>
    public event Action<Entity, Actor, int, DamageType> FinalDamageDone = delegate { };

    /// <summary>It was healed (by the given amount).</summary>
    public event Action<Entity, int> Healed = delegate { };

    /// <returns>The amount that could actually be healed, or null when it cannot be healed or has no such
    /// stat.</returns>
    public int? Heal(int amount, bool isShields)
    {
        var healed = owner.HasModificationFlag(EntityModificationFlag.CannotBeHealed)
            ? null
            : _stats.Heal(amount, isShields);
        if (healed is not null)
            Healed(owner, healed.Value);

        return healed;
    }

    /// <summary>
    /// An attack of the given type from the attacker: its attack damage (in a preview, plus its on-hit damage and what the
    /// attacked target's reactions to it would deal, see <see cref="Entity.SimulateAttackedDamage"/>).
    /// </summary>
    /// <remarks>
    /// A preview (simulation) runs the same pipeline but leaves everything as it was: damage interceptions it uses are
    /// given back afterwards and don't end their behaviours.
    /// </remarks>
    /// <param name="hit">In a preview, the entity the attack hits, whose damage this one shares (the attacker's on-hit
    /// effects are validated on it); by default this one.</param>
    public (int Damage, bool IsLethal) ReceiveAttack(Actor attacker, AttackType attackType, bool isSimulation,
        Entity? hit = null)
    {
        if (isSimulation is false)
            return AbsorbDamage(attacker, GetAttackDamage(attacker, attackType, false).Amount, false, false);

        var interceptionsLeft = owner.Behaviours.OfType<InterceptDamage>()
            .Select(interceptor => (Interceptor: interceptor, interceptor.InterceptionsLeft))
            .ToList();
        try
        {
            var simulatedOnHitDamage = attacker.SimulateOnHitDamage(attackType, hit ?? owner, owner);
            var simulatedReactionDamage = (hit ?? owner).SimulateAttackedDamage(attacker, owner);
            var (attackDamage, _) = GetAttackDamage(attacker, attackType, true);
            return AbsorbDamage(attacker, attackDamage + simulatedOnHitDamage + simulatedReactionDamage, false, true);
        }
        finally
        {
            foreach (var (interceptor, left) in interceptionsLeft)
                interceptor.RestoreInterceptionsLeft(left);
        }
    }

    /// <summary>
    /// It (or something sharing damage with it) fell from high ground: half its maximum vitals as pure damage.
    /// </summary>
    /// <param name="from">The actor the damage counts as done by: who fell.</param>
    public void TakeFallDamage(Actor from)
    {
        var vitalsAmount = _stats.HasShields
            ? _stats.Shields!.MaxAmount + _stats.Health!.MaxAmount
            : _stats.Health?.MaxAmount ?? 0;
        var (damage, _) = GetDamage(from, vitalsAmount / 2, DamageType.Pure, true, false);
        AbsorbDamage(from, damage, false, false);
    }

    /// <summary>
    /// The preview of an attack of the type from the attacker on its owner, for each entity it would hurt: this one and
    /// those sharing its damage (<see cref="Entity.HitReaches"/>), in that order, each with its attack damage, the
    /// attacker's on-hit damage and what its owner's reactions to the attack would deal (e.g. a mark consumed), resolved
    /// against itself, and whether that would destroy it; then what the attacker's ammunition for the attack type would
    /// deal (<see cref="Ammunition"/>, a dry run of its on-hit effects), added to the entities already there. Where an
    /// ability stands in for the attack, that ability's damage instead (its owner's first).
    /// </summary>
    public IReadOnlyList<(Entity Entity, int Damage, bool IsLethal)> PreviewAttack(Actor attacker, AttackType attackType)
    {
        if (attacker.OverrideOf(attackType) is { } attackOverride
            && (attackOverride.ValidateAttackOn(owner).IsValid || attackOverride.Blueprint.FallbackToAttack is false))
            return attackOverride.PreviewDamageTo(owner)
                .OrderByDescending(pair => pair.Key.Equals(owner))
                .Select(pair => (pair.Key, pair.Value.Damage, pair.Value.IsLethal))
                .ToList();

        var ammunitions = Combat.AmmunitionsFor(attacker, attackType);
        var preview = ammunitions.All(ammunition => ammunition.Blueprint.ApplyOriginalAttackToTarget)
            ? owner.HitReaches()
                .Select(hurt => (hurt, hurt.Vitals!.ReceiveAttack(attacker, attackType, true, owner)))
                .Select(pair => (pair.hurt, pair.Item2.Damage, pair.Item2.IsLethal))
                .ToList()
            : [];
        if (ammunitions.Count == 0)
            return preview;

        var reached = preview.Select(entry => entry.hurt).ToHashSet();
        var dryRun = new DryRun();
        try
        {
            foreach (var chain in ammunitions.SelectMany(ammunition => ammunition.OnHitChains(owner, reached)))
            {
                chain.DryRun = dryRun;
                if (chain.ValidateLast().IsValid)
                    chain.ExecuteLast();
            }
        }
        finally
        {
            dryRun.Restore();
        }

        foreach (var (hurt, (damage, isLethal)) in dryRun.Damage)
        {
            var index = preview.FindIndex(entry => entry.hurt.Equals(hurt));
            if (index < 0)
            {
                preview.Add((hurt, damage, isLethal));
                continue;
            }

            var total = preview[index].Damage + damage;
            preview[index] = (hurt, total,
                preview[index].IsLethal || isLethal || total >= hurt.Stats!.GetCurrentVitals(false));
        }

        return preview;
    }

    /// <summary>
    /// Damage of a type from a source: resolved, intercepted and reduced by armour, then absorbed.
    /// </summary>
    /// <param name="dealtWith">The stats it is dealt with (for a type taking the source's attack damage), when not the
    /// source's own (e.g. those a doodad copied from it).</param>
    public (int Damage, bool IsLethal) ReceiveDamage(Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation, ActorStats? dealtWith = null)
    {
        var (finalAmount, finalType) = GetDamage(source, amount, type, ignoreArmour, isSimulation, dealtWith);

        if (isSimulation is false)
        {
            var currentVitals = _stats.GetCurrentVitals(ignoreShields);
            var finalDamageAmount = finalAmount > currentVitals ? currentVitals : finalAmount;
            FinalDamageDone(owner, source, (int)finalDamageAmount, finalType);
        }

        return AbsorbDamage(source, finalAmount, ignoreShields, isSimulation);
    }

    /// <summary>
    /// Takes the damage on shields, then health; destroys the owner when its health is gone. A simulation only
    /// tells whether it would be lethal.
    /// </summary>
    public (int Damage, bool IsLethal) AbsorbDamage(Actor source, int amount, bool ignoreShields, bool isSimulation)
    {
        if (isSimulation)
            return _stats.SimulateDamage(amount, ignoreShields);

        var isDepleted = _stats.AbsorbDamage(amount, ignoreShields);
        if (_stats.HasHealth is false)
            return (0, false);

        if (isDepleted)
            owner.Destroy(source);

        return (0, false);
    }

    /// <summary>
    /// Damage after type resolution, interception by the owner's behaviours (each once, the damage resolved again
    /// after an interception that deals a special type instead) and armour; notifies the damage dealt
    /// (<see cref="RawDamageDone"/>) unless it is a preview.
    /// </summary>
    public (int Amount, DamageType Type) GetDamage(Actor from, int damage, DamageType type, bool ignoreArmour,
        bool isSimulation, ActorStats? dealtWith = null)
    {
        var (initialAmount, initialType) = ResolveDamageType(damage, type, from, dealtWith);
        var (interceptedAmount, interceptedType) = InterceptDamage(initialAmount, initialType, from, isSimulation);
        var (adjustedAmount, adjustedType) = ResolveDamageType(interceptedAmount, interceptedType, from, dealtWith);

        if (isSimulation is false)
            RawDamageDone(owner, from, adjustedAmount, adjustedType);

        var amountAfterArmour = _stats.ResolveArmour(adjustedAmount, adjustedType, ignoreArmour);
        return (amountAfterArmour, adjustedType);
    }

    /// <summary>
    /// Resolves special damage types (current/override/target melee or ranged) with the raw attack damage of the
    /// source (or of the stats it is dealt with) or of its own against its attributes: not intercepted, not
    /// reduced by armour and not dealt itself, so resolving has no side effects.
    /// </summary>
    public (int Amount, DamageType Type) ResolveDamageType(int damage, DamageType type, Actor from,
        ActorStats? dealtWith = null) =>
        DamageTypeResolver.Resolve(damage, type,
            attackType => GetRawAttackDamage(dealtWith ?? from.Stats, attackType),
            attackType => GetRawAttackDamage(_stats, attackType));

    /// <summary>
    /// The attack damage of the stats' attack of the type against its attributes, before interception and armour;
    /// 0 when they have no such attack.
    /// </summary>
    private int GetRawAttackDamage(ActorStats stats, AttackType attackType)
    {
        var attack = stats.GetAttack(attackType);
        return attack is null ? 0 : ActorStats.GetAttackDamage(attack, attributes);
    }

    private (int Amount, DamageType Type) GetAttackDamage(Actor from, AttackType attackType, bool isSimulation)
    {
        var attack = attackType.Equals(AttackType.Melee) ? from.Stats.MeleeAttack : from.Stats.RangedAttack;
        if (attack is null)
            return (0, DamageType.Pure);

        var damage = ActorStats.GetAttackDamage(attack, attributes);
        var damageType = attackType.Equals(AttackType.Melee) ? DamageType.Melee : DamageType.Ranged;

        var finalDamage = GetDamage(from, damage, damageType, attack.IgnoresArmour, isSimulation);

        var currentVitals = (_stats.Shields?.CurrentAmount ?? 0) + (_stats.Health?.CurrentAmount ?? 0);
        var finalDamageAmount = finalDamage.Amount > currentVitals ? currentVitals : finalDamage.Amount;
        if (isSimulation is false)
            FinalDamageDone(owner, from, (int)finalDamageAmount, finalDamage.Type);
        return finalDamage;
    }

    /// <summary>
    /// The owner's damage-intercepting behaviours in turn (those with multiplied amounts last); each sees the damage
    /// resolved again.
    /// </summary>
    private (int Amount, DamageType Type) InterceptDamage(int damage, DamageType type, Actor from,
        bool isSimulation)
    {
        var interceptDamageBehaviours = owner.Behaviours.OfType<InterceptDamage>()
            .OrderBy(i => i.HasMultiplication())
            .ToList();

        if (interceptDamageBehaviours.Count == 0)
            return (damage, type);

        var currentDamage = damage;
        var currentType = type;
        foreach (var interceptDamage in interceptDamageBehaviours)
        {
            var (resolvedDamage, resolvedType) = ResolveDamageType(currentDamage, currentType, from);
            (currentDamage, currentType) = interceptDamage.Resolve(resolvedDamage, resolvedType, from, owner,
                isSimulation);
        }

        return (currentDamage, currentType);
    }
}
