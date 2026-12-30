using LowAgeCommon.Extensions;

namespace LowAgeCore;

/// <summary>
/// How an entity that can be hurt is hurt and healed: the one pipeline every damage goes through (its type resolved, the
/// owner's interceptions, armour, shields then health, the owner destroyed when its health is gone) and its previews.
/// Every actor has one (<see cref="Entity.Vitals"/>), and a doodad standing in as one (<see cref="Doodad.StandsIn"/>).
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
    /// <param name="dryRun">The dry run the preview is part of, given what those taking a share of the damage would take;
    /// it gives the interceptions used back itself.</param>
    public (int Damage, bool IsLethal) ReceiveAttack(Actor attacker, AttackType attackType, bool isSimulation,
        Entity? hit = null, DryRun? dryRun = null)
    {
        if (isSimulation is false)
        {
            var (damage, _, shares) = GetAttackDamage(attacker, attackType, false);
            var received = AbsorbDamage(attacker, damage, false, false);
            DealShares(attacker, shares, null);
            return received;
        }

        var preview = dryRun ?? new DryRun();
        preview.Hitting(owner);
        try
        {
            var simulatedOnHitDamage = attacker.SimulateOnHitDamage(attackType, hit ?? owner, owner, preview);
            var simulatedReactionDamage = (hit ?? owner).SimulateAttackedDamage(attacker, owner, preview);
            var (attackDamage, _, shares) = GetAttackDamage(attacker, attackType, true);
            DealShares(attacker, shares, preview);
            return AbsorbDamage(attacker, attackDamage + simulatedOnHitDamage + simulatedReactionDamage, false, true);
        }
        finally
        {
            if (dryRun is null)
                preview.Restore();
        }
    }

    /// <summary>
    /// It (or something sharing damage with it) fell from high ground: half its maximum vitals as pure damage.
    /// </summary>
    /// <param name="from">The actor the damage counts as done by: who fell (<see cref="Entity.ActorBehind"/>).</param>
    public void TakeFallDamage(Actor from)
    {
        var vitalsAmount = _stats.HasShields
            ? _stats.Shields!.MaxAmount + _stats.Health!.MaxAmount
            : _stats.Health?.MaxAmount ?? 0;
        var (damage, _, shares) = GetDamage(from, vitalsAmount / 2, DamageType.Pure, true, false);
        AbsorbDamage(from, damage, false, false);
        DealShares(from, shares, null);
    }

    /// <summary>
    /// The preview of an attack of the type from the attacker on its owner, for each entity it would hurt: this one and
    /// those sharing its damage (<see cref="Entity.HitReaches"/>), in that order, each with its attack damage, the
    /// attacker's on-hit damage and what its owner's reactions to the attack would deal (e.g. a mark consumed), resolved
    /// against itself, and whether that would destroy it; then those taking a share of that damage
    /// (<see cref="Data.InterceptDamage.ShareWith"/>) and what the attacker's ammunition for the attack type would deal
    /// (<see cref="Ammunition"/>, a dry run of its on-hit effects), added to the entities already there. Where an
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
        var preview = new List<(Entity Hurt, int Damage, bool IsLethal)>();
        var dryRun = new DryRun();
        try
        {
            if (ammunitions.All(ammunition => ammunition.Blueprint.ApplyOriginalAttackToTarget))
            {
                foreach (var hurt in owner.HitReaches())
                {
                    var (damage, isLethal) = hurt.Vitals!.ReceiveAttack(attacker, attackType, true, owner, dryRun);
                    preview.Add((hurt, damage, isLethal));
                }
            }

            var reached = preview.Select(entry => entry.Hurt).ToHashSet();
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
            var index = preview.FindIndex(entry => entry.Hurt.Equals(hurt));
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
    /// <param name="dryRun">The dry run a simulation is part of, given what those taking a share of it would take.</param>
    public (int Damage, bool IsLethal) ReceiveDamage(Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation, ActorStats? dealtWith = null, DryRun? dryRun = null)
        => Receive(source, amount, type, ignoreArmour, ignoreShields, isSimulation, dealtWith, dryRun, true);

    private (int Damage, bool IsLethal) Receive(Actor source, int amount, DamageType type, bool ignoreArmour,
        bool ignoreShields, bool isSimulation, ActorStats? dealtWith, DryRun? dryRun, bool sharesOn)
    {
        var (finalAmount, finalType, shares) = GetDamage(source, amount, type, ignoreArmour, isSimulation, dealtWith,
            sharesOn);

        if (isSimulation is false)
        {
            var currentVitals = _stats.GetCurrentVitals(ignoreShields);
            var finalDamageAmount = finalAmount > currentVitals ? currentVitals : finalAmount;
            FinalDamageDone(owner, source, (int)finalDamageAmount, finalType);
        }

        var received = AbsorbDamage(source, finalAmount, ignoreShields, isSimulation);
        if (isSimulation is false || dryRun is not null)
            DealShares(source, shares, dryRun);
        return received;
    }

    /// <summary>
    /// Deals the shares of a damage the owner received, by who dealt it, to those taking them: through their own
    /// interceptions, armour and shields, whatever the damage ignored, and never shared on. All were decided before the
    /// owner was hurt, so its death doesn't spare them. In a dry run, records what they would take.
    /// </summary>
    private void DealShares(Actor from, IReadOnlyList<Share> shares, DryRun? dryRun)
    {
        foreach (var (to, amount, type) in shares)
        {
            if (to.Lifecycle.IsBeingDestroyed || dryRun?.IsDestroyed(to) is true)
                continue;

            dryRun?.Hitting(to);
            var (damage, _) = to.Vitals!.Receive(from, amount, type, false, false, dryRun is not null, null, dryRun, false);
            dryRun?.Shared(owner, to, damage);
        }
    }

    /// <summary>
    /// Takes the damage on shields, then health; destroys the owner when its health is gone. A simulation only
    /// tells whether it would be lethal.
    /// </summary>
    private (int Damage, bool IsLethal) AbsorbDamage(Actor source, int amount, bool ignoreShields, bool isSimulation)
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
    /// (<see cref="RawDamageDone"/>) unless it is a preview. With the shares others take of it.
    /// </summary>
    private (int Amount, DamageType Type, IReadOnlyList<Share> Shares) GetDamage(Actor from, int damage, DamageType type,
        bool ignoreArmour, bool isSimulation, ActorStats? dealtWith = null, bool sharesOn = true)
    {
        var (initialAmount, initialType) = ResolveDamageType(damage, type, from, dealtWith);
        var (interceptedAmount, interceptedType, shares) = InterceptDamage(initialAmount, initialType, from, isSimulation,
            sharesOn, dealtWith);
        var (adjustedAmount, adjustedType) = ResolveDamageType(interceptedAmount, interceptedType, from, dealtWith);

        if (isSimulation is false)
            RawDamageDone(owner, from, adjustedAmount, adjustedType);

        var amountAfterArmour = _stats.ResolveArmour(adjustedAmount, adjustedType, ignoreArmour);
        return (amountAfterArmour, adjustedType, shares);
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

    private (int Amount, DamageType Type, IReadOnlyList<Share> Shares) GetAttackDamage(Actor from, AttackType attackType,
        bool isSimulation)
    {
        var attack = attackType.Equals(AttackType.Melee) ? from.Stats.MeleeAttack : from.Stats.RangedAttack;
        if (attack is null)
            return (0, DamageType.Pure, []);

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
    /// resolved again, as the one before left it. Those reduced once for all their owners
    /// (<see cref="Data.InterceptDamage.ReduceOnceForAllOwners"/>) all see the same damage and each share their amount of
    /// it, but it is replaced and reduced once.
    /// </summary>
    private (int Amount, DamageType Type, IReadOnlyList<Share> Shares) InterceptDamage(int damage, DamageType type,
        Actor from, bool isSimulation, bool sharesOn, ActorStats? dealtWith)
    {
        var interceptors = owner.Behaviours.OfType<InterceptDamage>()
            .OrderBy(interceptor => interceptor.HasMultiplication())
            .ToList();
        var shares = new List<Share>();
        while (interceptors.Count > 0)
        {
            var next = interceptors[0];
            var together = next.Blueprint.ReduceOnceForAllOwners
                ? interceptors.Where(interceptor => interceptor.Blueprint.Id.Equals(next.Blueprint.Id)).ToList()
                : [next];
            interceptors.RemoveAll(together.Contains);

            var (resolvedDamage, resolvedType) = ResolveDamageType(damage, type, from, dealtWith);
            var results = together
                .Select(interceptor => interceptor.Resolve(resolvedDamage, resolvedType, from, owner, sharesOn, isSimulation))
                .ToList();
            shares.AddRange(results.Select(result => result.Share).OfType<Share>());
            (damage, type, _) = results.FirstOrDefault(result => result.Share is not null) is { Share: not null } sharing
                ? sharing
                : results[0];
        }

        return (damage, type, shares);
    }
}
