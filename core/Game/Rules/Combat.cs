namespace LowAgeCore;

/// <summary>
/// Attacks: whether an actor can attack a target, this peer's attack requests (the attacker's passives react) and
/// applying confirmed attacks.
/// </summary>
public sealed class Combat(GameWorld world)
{
    /// <summary>
    /// Whether the source can attack the target with an attack of the type: the target can be targeted by it (any
    /// team's for a source that <see cref="Actor.CanAttackAnyTeam"/>), doesn't stand as one with it
    /// (<see cref="EntityBody"/>), is a unit (or stands for one) when the source must attack
    /// (<see cref="EntityModificationFlag.MustExecuteAttack"/>), and it has an action left for the attack.
    /// </summary>
    public ValidationResult ValidateAttack(Actor source, Entity target, AttackType attackType)
    {
        var canBeTargeted = target.CanBeTargetedBy(source,
            world.Options.AllowSameTeamCombat || source.CanAttackAnyTeam);
        if (canBeTargeted.IsValid is false)
            return canBeTargeted;

        if (EntityBody.Of(source, world.Entities.All).Members.Contains(target.AimedAt))
            return ValidationResult.Invalid("This unit cannot attack what it stands as one with.");

        if (source.HasModificationFlag(EntityModificationFlag.MustExecuteAttack) && target.AimedAt is not Unit)
            return ValidationResult.Invalid("This unit must attack a unit.");

        if (IsInRange(source, target, attackType) is false)
            return ValidationResult.Invalid("Invalid attack target.");

        return source.CanAttack(attackType)
            ? ValidationResult.Valid
            : ValidationResult.Invalid(
                $"This unit has no action for a {(attackType.Equals(AttackType.Melee) ? "melee" : "ranged")} attack.");
    }

    /// <summary>The target stands on one of the tiles the source can attack with the attack type.</summary>
    public bool IsInRange(Actor source, Entity target, AttackType attackType) => source
        .GetAttackTargetTiles(attackType, world.RequiredMap)
        .Any(tile => tile.GetOccupants().Contains(target));

    /// <summary>
    /// The actor attacks the target: if valid, its passives react to the attack (e.g. on-hit effects) and the attack
    /// is requested from all peers, on what the target stands for (<see cref="Entity.AimedAt"/>: in range where the
    /// target is, resolved against the actor it stands for).
    /// </summary>
    public ValidationResult RequestAttack(Actor source, Entity target, AttackType attackType)
    {
        var validation = ValidateAttack(source, target, attackType);
        if (validation.IsValid is false)
            return validation;

        var aimedAt = target.AimedAt;
        foreach (var passive in source.Abilities.OfType<Passive>())
            passive.OnAttackExecuted(attackType, aimedAt);

        world.Request(new EntityAttackedEvent
        {
            SourceId = source.InstanceId,
            TargetId = aimedAt.InstanceId,
            AttackType = attackType
        });
        return ValidationResult.Valid;
    }

    /// <summary>
    /// A confirmed attack: the attacker (unless being destroyed) uses its action, and the target (unless gone or
    /// being destroyed, e.g. by the attacker's on-hit effects, requested before the attack) receives the attack, it and
    /// the actors sharing its damage in turn (<see cref="Entity.HitReaches"/>), each as if attacked itself. Then the
    /// target, unless the hit destroyed it, reacts to being attacked (<see cref="Entity.Attacked"/>).
    /// </summary>
    public void Apply(EntityAttackedEvent @event)
    {
        if (world.Entities.GetById(@event.SourceId) is not Actor source || source.Lifecycle.IsBeingDestroyed)
            return;

        source.ActionEconomy.Attacked(@event.AttackType);

        var target = world.Entities.GetById(@event.TargetId);
        if (target is null || target.Lifecycle.IsBeingDestroyed)
            return;

        foreach (var actor in target.HitReaches())
        {
            if (actor.Lifecycle.IsBeingDestroyed is false)
                actor.ReceiveAttack(source, @event.AttackType, false);
        }

        if (target.Lifecycle.IsBeingDestroyed is false)
            target.ReportAttacked(source, @event.AttackType);
    }
}
