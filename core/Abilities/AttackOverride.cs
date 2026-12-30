namespace LowAgeCore;

/// <summary>
/// A targeted ability standing in for one attack of its owner (<see cref="Data.AttackOverride"/>): attacking a target
/// with an attack of its type activates it on that target (<see cref="Combat.RequestAttack"/>), and it is never used
/// otherwise. It is checked and executed as a targeted ability, as its owner's action ends, but takes the attack's action
/// (there as that attack is: not while attacks are disabled or out of ammunition) instead of the ability action, once per
/// attack: with several attacks in an action, the same target can be attacked as often.
/// </summary>
public class AttackOverride : Target, IClassFromBlueprint<Data.AttackOverride>
{
    public new Data.AttackOverride Blueprint { get; }

    public AttackType AttackType => Blueprint.AttackType;

    public AttackOverride(Data.AttackOverride blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <summary>As the attack it stands in for.</summary>
    public override bool? IsAllowedAfterMoving => AttackType.Equals(AttackType.Melee)
        ? Owner.ActionEconomy.Config.MeleeAttackActionAllowedAfterMinimumMovement
        : Owner.ActionEconomy.Config.RangedAttackActionAllowedAfterMinimumMovement;

    /// <summary>Its effects are each judged on their own: those that validate are executed.</summary>
    protected override bool EveryEffectMustPass => false;

    /// <summary>Attacking the same target again is another attack.</summary>
    protected override bool ReplacesTheSameActivation => false;

    /// <summary>The tiles it covers from where its owner stands (both levels where its area covers positions).</summary>
    public IList<Tile> GetCoveredTiles(GameMap map) => GetTargetTiles() ?? GetTargetPositions()
        .SelectMany(position => new[] { map.Grid.GetTile(position, true), map.Grid.GetTile(position, false) })
        .OfType<Tile>()
        .ToList();

    /// <summary>Whether attacking the target can activate it now.</summary>
    public ValidationResult ValidateAttackOn(Entity target) => Disabled
        ? DisabledRefusal
        : ValidateActivation(RequestFor(target));

    /// <summary>Whether attacking the tile can activate it now: only when its effects aim at a tile.</summary>
    public ValidationResult ValidateAttackOn(Tile tile) => Disabled
        ? DisabledRefusal
        : TargetsTiles
            ? ValidateActivation(RequestFor(tile))
            : NothingToAttack;

    /// <summary>Attacks the target: activates it there, if it can be.</summary>
    public ValidationResult Attack(Entity target) => Activate(RequestFor(target)).Result;

    /// <summary>Attacks the tile, whatever stands on it (see <see cref="ValidateAttackOn(Tile)"/>).</summary>
    public ValidationResult Attack(Tile tile) => TargetsTiles ? Activate(RequestFor(tile)).Result : NothingToAttack;

    /// <summary>An attack aimed at a tile where only an entity can be attacked.</summary>
    public static ValidationResult NothingToAttack => ValidationResult.Invalid("There is nothing to attack there.");

    /// <summary>The damage attacking the target would do (see <see cref="Target.PreviewDamage"/>).</summary>
    public IReadOnlyDictionary<Entity, (int Damage, bool IsLethal)> PreviewDamageTo(Entity target)
    {
        var request = RequestFor(target);
        return PreviewDamage(request.Tile, request.Entity);
    }

    /// <summary>
    /// Aimed at the target or, when its effects aim at a tile, at the first tile the target stands on in its area.
    /// </summary>
    private TargetRequest RequestFor(Entity target)
    {
        if (TargetsTiles is false)
            return new TargetRequest { IsRequeued = false, UseConsumableResources = true, Tile = null, Entity = target };

        var tiles = Services.Map()?.Grid.GetOccupiedTiles(target).ToList() ?? [];
        return RequestFor(tiles.FirstOrDefault(tile => IsWithinTargetArea(tile, null)) ?? tiles.FirstOrDefault());
    }

    private static TargetRequest RequestFor(Tile? tile) => new()
    {
        IsRequeued = false,
        UseConsumableResources = true,
        Tile = tile,
        Entity = null
    };

    protected override AbilityValidator.IAbilityValidatorItem HasAction(bool isRequeued)
        => new AbilityValidator.ActorHasAttackAction
        {
            Actor = Owner,
            AttackType = AttackType,
            IsRequeued = isRequeued
        };

    /// <summary>The attack's action is spent, for each attack.</summary>
    protected override bool ReserveAction()
    {
        Owner.AddWorkingOnAbility(this, Blueprint.TurnPhase, CasterConsumesAction);
        Owner.ActionEconomy.Attacked(AttackType);
        return true;
    }

    /// <summary>
    /// The attack is given back with each activation cancelled before it executed (see <see cref="CancelActivation"/>).
    /// </summary>
    public override void RefundAction()
    {
    }

    public override void CancelActivation(TargetRequest request)
    {
        var pending = FocusOf(request) is { } focus && HasExecuted(focus) is false;
        base.CancelActivation(request);
        if (pending)
            Owner.ActionEconomy.GiveBackAttack(AttackType);
    }
}
