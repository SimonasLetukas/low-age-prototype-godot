using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Entity with stats, an action economy and attributes: a <see cref="Unit"/> or a <see cref="Structure"/>.
/// </summary>
public class Actor : Entity, IClassFromBlueprint<Data.Actor>, ITurnActor
{
    /// <summary>Raw damage (after type resolution and interception, before armour) the actor received.</summary>
    public event Action<Actor, Actor, int, DamageType> RawDamageDone = delegate { };

    /// <summary>Damage the actor received, capped at its remaining vitals.</summary>
    public event Action<Actor, Actor, int, DamageType> FinalDamageDone = delegate { };

    public new Data.Actor Blueprint { get; }
    public ActorStats Stats { get; }
    public ActionEconomy ActionEconomy { get; }
    public IList<ActorAttribute> Attributes => Blueprint.ActorAttributes;
    public IsometricRotation Rotation { get; private set; } = IsometricRotation.BottomRight;

    /// <summary>
    /// Extra damage this actor's on-hit effects would deal to a target with an attack of the given type; used in
    /// attack previews. Set by whoever knows the actor's passive abilities.
    /// </summary>
    public Func<AttackType, Actor, int>? SimulateOnHitDamage { get; set; }

    public bool CannotBeHealed => HasModificationFlag(EntityModificationFlag.CannotBeHealed);
    public bool AbilitiesDisabled => HasModificationFlag(EntityModificationFlag.AbilitiesDisabled);

    /// <summary>
    /// The ability limits of the <see cref="ActionEconomy"/> (one ability action per phase when the actor has
    /// abilities for that phase) are configured by the owner once the actor's abilities exist.
    /// </summary>
    public Actor(Data.Actor blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        Stats = new ActorStats(blueprint.Statistics);
        ActionEconomy = new ActionEconomy
        {
            Config =
            {
                MaxMeleeAttackActions = Stats.HasMeleeAttack ? 1 : 0,
                MaxRangedAttackActions = Stats.HasRangedAttack ? 1 : 0,
                MovementAllowed = this is Unit
            }
        };
    }

    public virtual void RotateClockwise() => Rotation = Rotation.RotatedClockwise();

    /// <returns>The amount that could actually be healed, or null when the actor cannot be healed or has no such
    /// stat.</returns>
    /// <summary>
    /// Where the actor sees from and how far: its occupied positions (plus the positions along a path it moves
    /// along); null when it has no vision.
    /// </summary>
    public (ISet<Vector2Int> From, int Range)? GetVision(IEnumerable<Vector2Int>? alongPath = null)
    {
        if (Stats.HasVision is false)
            return null;

        var from = OccupyingPositions.ToHashSet();
        foreach (var position in alongPath ?? [])
            from.Add(position);

        return (from, (int)Stats.Vision!.CurrentAmount);
    }

    /// <summary>The actor was healed (by the given amount).</summary>
    public event Action<Actor, int> Healed = delegate { };

    public int? Heal(int amount, bool isShields)
    {
        var healed = CannotBeHealed ? null : Stats.Heal(amount, isShields);
        if (healed is not null)
            Healed(this, healed.Value);

        return healed;
    }

    /// <summary>
    /// An attack of the given type from the attacker: its attack damage (in a preview, plus its on-hit damage).
    /// </summary>
    public (int Damage, bool IsLethal) ReceiveAttack(Actor attacker, AttackType attackType, bool isSimulation)
    {
        var simulatedOnHitDamage = isSimulation ? attacker.SimulateOnHitDamage?.Invoke(attackType, this) ?? 0 : 0;
        var (attackDamage, _) = GetAttackDamage(attacker, attackType, isSimulation);
        var summedDamage = attackDamage + simulatedOnHitDamage;

        return AbsorbDamage(attacker, summedDamage, false, isSimulation);
    }

    /// <summary>
    /// Damage of a type from a source: resolved, intercepted and reduced by armour, then absorbed.
    /// </summary>
    public (int Damage, bool IsLethal) ReceiveDamage(Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation)
    {
        var (finalAmount, finalType) = GetDamage(source, amount, type, ignoreArmour, isSimulation);

        if (isSimulation is false)
        {
            var currentVitals = Stats.GetCurrentVitals(ignoreShields);
            var finalDamageAmount = amount > currentVitals ? currentVitals : amount;
            FinalDamageDone(this, source, (int)finalDamageAmount, finalType);
        }

        return AbsorbDamage(source, finalAmount, ignoreShields, isSimulation);
    }

    /// <summary>
    /// Takes the damage on shields, then health; destroys the actor when its health is gone. A simulation only
    /// tells whether it would be lethal.
    /// </summary>
    public (int Damage, bool IsLethal) AbsorbDamage(Actor source, int amount, bool ignoreShields, bool isSimulation)
    {
        if (isSimulation)
            return Stats.SimulateDamage(amount, ignoreShields);

        var isDepleted = Stats.AbsorbDamage(amount, ignoreShields);
        if (Stats.HasHealth is false)
            return (0, false);

        if (isDepleted)
            Destroy(source);

        return (0, false);
    }

    /// <summary>
    /// Damage after type resolution, interception by the actor's behaviours (a second resolution) and armour.
    /// </summary>
    public (int Amount, DamageType Type) GetDamage(Actor from, int damage, DamageType type, bool ignoreArmour,
        bool isSimulation)
    {
        var (initialAmount, initialType) = ResolveDamageType(damage, type, from, isSimulation);
        var (interceptedAmount, interceptedType) = InterceptDamage(initialAmount, initialType, from, isSimulation);
        var (adjustedAmount, adjustedType) = ResolveDamageType(interceptedAmount, interceptedType, from,
            isSimulation);

        if (isSimulation is false)
            RawDamageDone(this, from, adjustedAmount, adjustedType);

        var amountAfterArmour = Stats.ResolveArmour(adjustedAmount, adjustedType, ignoreArmour);
        return (amountAfterArmour, adjustedType);
    }

    /// <summary>
    /// Resolves special damage types (current/override/target melee or ranged) with the attack damage of the source
    /// or of this actor.
    /// </summary>
    public (int Amount, DamageType Type) ResolveDamageType(int damage, DamageType type, Actor from,
        bool isSimulation) => DamageTypeResolver.Resolve(damage, type,
        attackType => GetAttackDamage(from, attackType, isSimulation).Amount,
        attackType => GetAttackDamage(this, attackType, isSimulation).Amount);

    private (int Amount, DamageType Type) GetAttackDamage(Actor from, AttackType attackType, bool isSimulation)
    {
        var attack = attackType.Equals(AttackType.Melee) ? from.Stats.MeleeAttack : from.Stats.RangedAttack;
        if (attack is null)
            return (0, DamageType.Pure);

        var damage = ActorStats.GetAttackDamage(attack, Attributes);
        var damageType = attackType.Equals(AttackType.Melee) ? DamageType.Melee : DamageType.Ranged;

        var finalDamage = GetDamage(from, damage, damageType, false, isSimulation);

        var currentVitals = (Stats.Shields?.CurrentAmount ?? 0) + (Stats.Health?.CurrentAmount ?? 0);
        var finalDamageAmount = finalDamage.Amount > currentVitals ? currentVitals : finalDamage.Amount;
        if (isSimulation is false)
            FinalDamageDone(this, from, (int)finalDamageAmount, finalDamage.Type);
        return finalDamage;
    }

    /// <summary>
    /// The actor's damage-intercepting behaviours in turn (those with multiplied amounts last); each sees the damage
    /// resolved again.
    /// </summary>
    private (int Amount, DamageType Type) InterceptDamage(int damage, DamageType type, Actor from,
        bool isSimulation)
    {
        var interceptDamageBehaviours = Behaviours.OfType<InterceptDamage>()
            .OrderBy(i => i.HasMultiplication())
            .ToList();

        if (interceptDamageBehaviours.Count == 0)
            return (damage, type);

        var currentDamage = damage;
        var currentType = type;
        foreach (var interceptDamage in interceptDamageBehaviours)
        {
            var (resolvedDamage, resolvedType) = ResolveDamageType(currentDamage, currentType, from, isSimulation);
            (currentDamage, currentType) = interceptDamage.Resolve(resolvedDamage, resolvedType, from, this);
        }

        return (currentDamage, currentType);
    }
}
