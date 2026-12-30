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
    /// (<see cref="EntityModificationFlag.MustExecuteAttack"/>), and it has an action left for the attack. An attack an
    /// ability stands in for (<see cref="AttackOverride"/>) is judged as that ability is, and as the attack only where the
    /// ability can't be used and falls back to it.
    /// </summary>
    public ValidationResult ValidateAttack(Actor source, Entity target, AttackType attackType)
    {
        if (source.OverrideOf(attackType) is not { } attackOverride)
            return ValidatePlainAttack(source, target, attackType);

        var overriding = ValidateOverride(attackOverride, target);
        return overriding.IsValid || attackOverride.Blueprint.FallbackToAttack is false
            ? overriding
            : ValidatePlainAttack(source, target, attackType);
    }

    /// <summary>
    /// Whether the source can attack the tile itself, whatever is on it: only with an attack an ability aimed at tiles
    /// stands in for (<see cref="AttackOverride"/>), and only where a unit is when it must attack
    /// (<see cref="EntityModificationFlag.MustExecuteAttack"/>).
    /// </summary>
    public static ValidationResult ValidateAttack(Actor source, Tile target, AttackType attackType)
    {
        if (source.OverrideOf(attackType) is not { TargetsTiles: true } attackOverride)
            return AttackOverride.NothingToAttack;

        return source.HasModificationFlag(EntityModificationFlag.MustExecuteAttack)
               && target.GetOccupants().Any(occupant => occupant.AimedAt.CountsAsUnit) is false
            ? MustAttackAUnit
            : attackOverride.ValidateAttackOn(target);
    }

    /// <summary>
    /// The actor attacks the tile (see <see cref="ValidateAttack(Actor, Tile, AttackType)"/>): the ability standing in for
    /// the attack is activated on it.
    /// </summary>
    public static ValidationResult RequestAttack(Actor source, Tile target, AttackType attackType)
    {
        var validation = ValidateAttack(source, target, attackType);
        return validation.IsValid ? source.OverrideOf(attackType)!.Attack(target) : validation;
    }

    private static ValidationResult MustAttackAUnit => ValidationResult.Invalid("This unit must attack a unit.");

    /// <summary>What an attack may be aimed at, then what the ability standing in for it says.</summary>
    private ValidationResult ValidateOverride(AttackOverride attackOverride, Entity target)
    {
        var mayAttack = MayAttack(attackOverride.Owner, target);
        return mayAttack.IsValid ? attackOverride.ValidateAttackOn(target) : mayAttack;
    }

    private ValidationResult ValidatePlainAttack(Actor source, Entity target, AttackType attackType)
    {
        var canBeTargeted = target.CanBeTargetedBy(source,
            world.Options.AllowSameTeamCombat || source.CanAttackAnyTeam);
        if (canBeTargeted.IsValid is false)
            return canBeTargeted;

        var mayAttack = MayAttack(source, target);
        if (mayAttack.IsValid is false)
            return mayAttack;

        return IsInRange(source, target, attackType)
            ? HasAttackLeft(source, attackType)
            : ValidationResult.Invalid("Invalid attack target.");
    }

    private ValidationResult MayAttack(Actor source, Entity target)
    {
        if (EntityBody.Of(source, world.Entities.All).Members.Contains(target.AimedAt))
            return ValidationResult.Invalid("This unit cannot attack what it stands as one with.");

        return source.HasModificationFlag(EntityModificationFlag.MustExecuteAttack) && target.AimedAt.CountsAsUnit is false
            ? MustAttackAUnit
            : ValidationResult.Valid;
    }

    /// <summary>Whether the source has the ammunition and an action left for an attack of the type.</summary>
    public static ValidationResult HasAttackLeft(Actor source, AttackType attackType)
    {
        if (source.Behaviours.OfType<Ammunition>().Any(ammunition => ammunition.IsFor(attackType) && ammunition.IsShort))
            return ValidationResult.Invalid("Out of ammunition.");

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
    /// target is, resolved against the actor it stands for). An ability standing in for the attack is activated on the
    /// target instead, where it can be used; no attack happens then, so nothing reacts to one.
    /// </summary>
    public ValidationResult RequestAttack(Actor source, Entity target, AttackType attackType)
    {
        if (source.OverrideOf(attackType) is { } attackOverride && ValidateOverride(attackOverride, target).IsValid)
            return attackOverride.Attack(target);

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
    /// those sharing its damage in turn (<see cref="Entity.HitReaches"/>), each as if attacked itself, unless an
    /// ammunition of the attacker leaves the attack's own hit out. Each ammunition of the attacker for the attack type is
    /// used, and its on-hit effects run on the target, one area hit with the attack's own (<see cref="Ammunition"/>).
    /// Then the target, unless destroyed by then, reacts to being attacked (<see cref="Entity.Attacked"/>).
    /// </summary>
    /// <remarks>
    /// Decided: an attacker first has to arrive where its attack takes it to deal damage to its target, so one destroyed
    /// before its attack applies (e.g. killed on its way by its own on-hit effects, as a grasping Parasite leaping onto
    /// flames under its prey) deals nothing.
    /// </remarks>
    public void Apply(EntityAttackedEvent @event)
    {
        if (world.Entities.GetById(@event.SourceId) is not Actor source || source.Lifecycle.IsBeingDestroyed)
            return;

        source.ActionEconomy.Attacked(@event.AttackType);
        var ammunitions = AmmunitionsFor(source, @event.AttackType);
        foreach (var ammunition in ammunitions)
            ammunition.Use();

        var target = world.Entities.GetById(@event.TargetId);
        if (target is null || target.Lifecycle.IsBeingDestroyed)
            return;

        var reached = new HashSet<Entity>();
        if (ammunitions.All(ammunition => ammunition.Blueprint.ApplyOriginalAttackToTarget))
        {
            foreach (var hurt in target.HitReaches())
            {
                reached.Add(hurt);
                if (hurt.Lifecycle.IsBeingDestroyed is false)
                    hurt.Vitals!.ReceiveAttack(source, @event.AttackType, false);
            }
        }

        foreach (var ammunition in ammunitions)
            ammunition.Hit(target, reached);

        if (target.Lifecycle.IsBeingDestroyed is false)
            target.ReportAttacked(source, @event.AttackType);
    }

    /// <summary>The attacker's ammunition used by an attack of the type.</summary>
    public static IList<Ammunition> AmmunitionsFor(Actor attacker, AttackType attackType) => attacker.Behaviours
        .OfType<Ammunition>()
        .Where(ammunition => ammunition.IsBeingDestroyed is false && ammunition.IsFor(attackType))
        .ToList();
}
