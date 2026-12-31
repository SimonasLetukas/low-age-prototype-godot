using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// An ability aimed at a tile or an entity within its target area, or at an entity and then a tile around it
/// (<see cref="Data.Target.PointAreaAfterTarget"/>): marks its target while a focus is queued and runs
/// its effects on the target when executed.
/// </summary>
public class Target : ActiveAbility<TargetRequest, TargetFocus>, IClassFromBlueprint<Data.Target>
{
    public new Data.Target Blueprint { get; }

    public bool WholeMapIsTargeted => Blueprint.TargetArea is Data.Map;

    /// <summary>
    /// The ability is aimed at a tile when its first effect targets a <see cref="Location.Point"/>, otherwise at an
    /// entity. An inherited location is never a tile here: the first effect has no previous effect to inherit from,
    /// and no effect's own default is a tile.
    /// </summary>
    public bool TargetsTiles => Blueprint.Effects.FirstOrDefault() is { } firstEffectId
                                && Services.Effects().Content.Effects
                                    .FirstOrDefault(effect => effect.Id.Equals(firstEffectId)) is { } firstEffect
                                && firstEffect.Target.Equals(Location.Point);

    public Target(Data.Target blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <summary>
    /// The tiles the owner can target from where it is, at their levels, when its target area is an attack's reach
    /// (<see cref="Data.AttackReach"/>); null for any other area (see <see cref="GetTargetPositions"/>).
    /// </summary>
    public IList<Tile>? GetTargetTiles() => ReachedTiles(Blueprint.TargetArea);

    /// <summary>Whether, once an entity is aimed at, a tile around it is aimed at too.</summary>
    public bool HasSecondAim => Blueprint.PointAreaAfterTarget is not null;

    /// <summary>The positions of the tiles the second aim can select, once the entity is aimed at (none without one).</summary>
    public IReadOnlyCollection<Vector2Int> GetSecondTargetPositions(Entity aimedAt)
        => Blueprint.PointAreaAfterTarget?.ToPositions(aimedAt.AimedAt, Services.Effects().MapSize).ToHashSet() ?? [];

    /// <summary>
    /// Whether its first aim can select the entity: everything activating it requires but what depends on the second aim's
    /// tile. As activating it for an ability aimed once.
    /// </summary>
    public ValidationResult ValidateFirstAim(Entity? entity) => HasSecondAim
        ? Validate(new TargetRequest { Tile = null, Entity = entity }, isFirstAimOnly: true)
        : ValidateActivation(new TargetRequest { Tile = null, Entity = entity });

    /// <summary>
    /// Whether it would do something to the entity, wherever that is: its effects find a target and pass. Nothing else that
    /// activating it requires is looked at (e.g. to decide whom to walk to).
    /// </summary>
    public ValidationResult ValidateEffectsOn(Entity entity)
    {
        var effects = GetEffects(null, entity).ToList();
        return AbilityValidator.With([
            new AbilityValidator.EntityCanBeTargeted { Entity = entity },
            new AbilityValidator.EffectsFindTargets { AimedAt = entity, NeedsEntity = true, Effects = effects },
            EffectsPass(effects)
        ]).Validate();
    }

    /// <summary>Positions the owner can target from where it is.</summary>
    public IEnumerable<Vector2Int> GetTargetPositions() 
        => GetTargetTiles()?.Select(tile => tile.Position).Distinct()
           ?? Blueprint.TargetArea.ToPositions(Owner, Services.Effects().MapSize);

    public override ValidationResult ValidateActivation(TargetRequest request) => Validate(request, false);

    private ValidationResult Validate(TargetRequest request, bool isFirstAimOnly) => AbilityValidator.With([
            new AbilityValidator.ActorIsCompleted
            {
                Actor = Owner
            },
            new AbilityValidator.EntityCanBeTargeted
            {
                Entity = request.Entity
            },
            new AbilityValidator.PlayerHasResearch
            {
                Research = Services.Research,
                Player = Owner.Player,
                ResearchNeeded = MissingResearch(),
            },
            new AbilityValidator.CorrectTurnPhase
            {
                CurrentTurnPhase = Services.CurrentPhase(),
                RequiredTurnPhase = Blueprint.TurnPhase,
                IsRequeued = request.IsRequeued
            },
            HasAction(request.IsRequeued),
            new AbilityValidator.CooldownCompleted
            {
                Cooldown = Cooldown
            },
            TargetWithinArea(HasSecondAim ? null : request.Tile, request.Entity),
            SecondAim(request, isFirstAimOnly),
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = request.UseConsumableResources,
                ConsumableCost = ConsumableCost,
                Player = Owner.Player
            },
            new AbilityValidator.EffectsFindTargets
            {
                AimedAt = request.Entity,
                NeedsEntity = TargetsTiles is false,
                Effects = GetEffects(request.Tile, request.Entity)
            },
            EffectsPass(GetEffects(request.Tile, request.Entity)),
            new AbilityValidator.CreationsPass
            {
                Creations = () => HasSecondAim && isFirstAimOnly is false
                    ? PreviewCreations(request.Tile, request.Entity)
                    : []
            }
        ])
        .Validate();

    /// <summary>The tile of the second aim is within its area around the entity aimed at (nothing without one).</summary>
    private AbilityValidator.SecondTargetWithinArea SecondAim(TargetRequest request, bool isFirstAimOnly) => new()
    {
        IsAimed = HasSecondAim && isFirstAimOnly is false,
        AvailablePositions = () => request.Entity is null ? [] : GetSecondTargetPositions(request.Entity),
        Tile = request.Tile
    };

    /// <summary>
    /// Whether it is refused when one of its effects doesn't validate; otherwise those that validate are executed.
    /// </summary>
    protected virtual bool EveryEffectMustPass => true;

    private AbilityValidator.EffectsValidatorsPass EffectsPass(IEnumerable<EffectChain> effects) => new()
    {
        Effects = effects,
        OneIsEnough = EveryEffectMustPass is false
    };

    /// <summary>The owner has the action it takes left.</summary>
    protected virtual AbilityValidator.IAbilityValidatorItem HasAction(bool isRequeued)
        => new AbilityValidator.ActorHasEnoughAction
        {
            ActionEconomy = Owner.ActionEconomy,
            AllowedAfterMoving = Blueprint.AllowedAfterMoving,
            ActionNeeded = CasterConsumesAction,
            IsRequeued = isRequeued
        };

    /// <summary>Executes those of its effects that validate, all judged before the first one executes.</summary>
    private static void Execute(IEnumerable<EffectChain> effects)
    {
        foreach (var effect in effects.Where(effect => effect.ValidateLast().IsValid).ToList())
            effect.ExecuteLast();
    }

    /// <summary>
    /// Whether what is aimed at (a tile, an entity) is within its target area from where its owner stands, as activating
    /// it requires.
    /// </summary>
    public bool IsWithinTargetArea(Tile? tile, Entity? entity)
        => TargetWithinArea(HasSecondAim ? null : tile, entity).Validate().IsValid
           && SecondAim(new TargetRequest { Tile = tile, Entity = entity }, false).Validate().IsValid;

    private AbilityValidator.IAbilityValidatorItem TargetWithinArea(Tile? tile, Entity? entity)
        => GetTargetTiles() is { } tiles
            ? new AbilityValidator.TargetWithinTiles
            {
                AvailableTiles = tiles,
                TargetTiles = TargetedTiles(tile, entity)
            }
            : new AbilityValidator.TargetWithinArea
            {
                AvailablePositions = GetTargetPositions(),
                TargetPositions = GetTargetedPositions(tile, entity)
            };

    /// <summary>The tiles aimed at: the tile, the tiles the entity occupies (at their levels).</summary>
    private IEnumerable<Tile> TargetedTiles(Tile? tile, Entity? entity)
    {
        var tiles = new List<Tile>();
        if (tile is not null)
            tiles.Add(tile);
        if (entity is not null && Services.Map() is { } map)
            tiles.AddRange(map.Grid.GetOccupiedTiles(entity));
        return tiles;
    }

    /// <summary>The targets are targeted by this ability (while its focus is queued).</summary>
    public void MarkTargeted(Tile? tile, Entity? entity)
    {
        entity?.TargetedBy.Add(this);
        tile?.TargetedBy.Add(this);
    }

    public void UnmarkTargeted(Tile? tile, Entity? entity)
    {
        entity?.TargetedBy.Remove(this);
        tile?.TargetedBy.Remove(this);
    }

    /// <summary>The queued focus of the request, if any.</summary>
    protected TargetFocus? FocusOf(TargetRequest request) => FocusQueue.FirstOrDefault(focus
        => Equals(focus.TargetEntity, request.EntityId) && Equals(focus.TargetTile, request.Tile?.Point));

    public override void CancelActivation(TargetRequest request)
    {
        var focus = FocusOf(request);
        if (focus is not null)
        {
            UnmarkTargeted(request.Tile, request.Entity);

            if (IsPaidByEveryPeer(focus) is false && focus.Reservation.ReservedConsumableResources.Any())
                RefundResources(focus.Reservation.ReservedConsumableResources);

            RemoveFocus(focus);
        }

        if (FocusQueue.Any() is false)
            RefundAction();
    }

    /// <summary>What the other targeted is targeted by it instead.</summary>
    protected override void OnFocusTakenOver(TargetFocus focus, Ability from)
    {
        var (tile, entity) = TargetsOf(focus);
        if (entity?.TargetedBy.Remove(from) is true)
            MarkTargeted(null, entity);
        if (tile?.TargetedBy.Remove(from) is true)
            MarkTargeted(tile, null);
    }

    /// <summary>Marks the targets, then reserves the action and resources.</summary>
    public override AbilityReservationResult HandleReservation(TargetRequest request)
    {
        MarkTargeted(request.Tile, request.Entity);
        return base.HandleReservation(request);
    }

    /// <summary>Pays the consumable cost when it is to be used: with the activation, not again while the rest is paid.</summary>
    protected override IList<Payment> ReserveResources(TargetRequest request)
        => request.UseConsumableResources ? ReserveConsumableCost() : [];

    protected override TargetFocus CreateFocus(TargetRequest request, AbilityReservationResult reservation) => new()
    {
        Requeued = false,
        Reservation = reservation,
        TargetEntity = request.Entity?.InstanceId,
        TargetTile = request.Tile?.Point
    };

    /// <summary>
    /// Whether the focus is paid; a focus of another player marks its targets here (its owner marked them when
    /// activating).
    /// </summary>
    public override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(TargetFocus focus)
    {
        if (focus.Reservation.IsReservedFor(Services.Perspective()!) is false)
        {
            var (tile, entity) = TargetsOf(focus);
            if (focus.TargetEntity is not null)
                MarkTargeted(null, entity);
            if (focus.TargetTile is not null)
                MarkTargeted(tile, null);
        }

        return Services.Resources.IsPaymentComplete(NonConsumableCost, focus.NonConsumableResourcesPaidSoFar);
    }

    /// <summary>
    /// Stops marking the targets, then executes the effects (when one still finds a target on an entity aimed at, and
    /// they still validate: otherwise its player is told why) and starts the cooldown.
    /// </summary>
    public override void ExecuteFocus(TargetFocus focus)
    {
        var (tile, entity) = TargetsOf(focus);
        if (focus.TargetEntity is not null)
            UnmarkTargeted(null, entity);
        if (focus.TargetTile is not null)
            UnmarkTargeted(tile, null);

        // After clearing the targeted-by marks: validation may check for this ability targeting
        var effects = GetEffects(tile, entity).ToList();
        if (new AbilityValidator.EffectsFindTargets { AimedAt = entity, Effects = effects }.Validate()
            is { IsValid: false } nothingToActOn)
        {
            Services.Effects().RaiseRefusalTold(Owner.Player, nothingToActOn.Message!);
            return;
        }

        var validationResult = AbilityValidator.With([EffectsPass(effects)]).Validate();

        if (validationResult.IsValid is false)
        {
            EffectChain.TellRefusals(effects);
            return;
        }

        _executing = focus;
        try
        {
            Execute(effects);
        }
        finally
        {
            _executing = null;
        }

        StartCooldown();
    }

    /// <summary>The focus whose effects are running (its own effects destroying its target don't cancel it).</summary>
    private TargetFocus? _executing;

    /// <summary>
    /// The damage the ability would do aimed at the targets, as it is now: its effects run as a dry run (see
    /// <see cref="DryRun"/>), on the same targets and in the same order as when it executes, changing nothing. For each
    /// actor it would damage: how much, and whether that would destroy it.
    /// </summary>
    public IReadOnlyDictionary<Entity, (int Damage, bool IsLethal)> PreviewDamage(Tile? tile, Entity? entity)
    {
        var dryRun = new DryRun();
        var effects = GetEffects(tile, entity).ToList();
        foreach (var effect in effects)
            effect.DryRun = dryRun;

        if (AbilityValidator.With([EffectsPass(effects)]).Validate().IsValid is false)
            return new Dictionary<Entity, (int, bool)>();

        try
        {
            Execute(effects);
        }
        finally
        {
            dryRun.Restore();
        }

        return dryRun.Damage;
    }

    /// <summary>
    /// What the ability would create aimed at the targets, as it is now, and whether it could be there: its effects run as a
    /// dry run, and with them those of the behaviours they would apply (<see cref="DryRun.FollowApplied"/>). Changes
    /// nothing.
    /// </summary>
    public IReadOnlyList<(Creation Creation, ValidationResult Result)> PreviewCreations(Tile? tile, Entity? entity)
    {
        var creations = new List<(Creation, ValidationResult)>();
        var dryRun = new DryRun();
        try
        {
            foreach (var effect in GetEffects(tile, entity))
                Run(effect);
            dryRun.FollowApplied(Run);
        }
        finally
        {
            dryRun.Restore();
        }

        return creations;

        void Run(EffectChain effect)
        {
            effect.DryRun = dryRun;
            var result = effect.ValidateLast();
            if (effect.Last is CreateEntity { Planned: { } planned } && result.IsValid is false)
                creations.Add((planned, result));
            if (result.IsValid is false)
                return;

            var before = dryRun.Created.Count;
            effect.ExecuteLast();
            creations.AddRange(dryRun.Created.Skip(before).Select(created => (created, ValidationResult.Valid)));
        }
    }

    /// <summary>
    /// The effect chains of the ability on its targets (the tile first, then the entity).
    /// </summary>
    public IEnumerable<EffectChain> GetEffects(Tile? tile, Entity? entity)
    {
        var initialTargets = new List<ITarget>();
        if (tile is not null)
            initialTargets.Add(tile);
        if (entity is not null)
            initialTargets.Add(entity.AimedAt);

        foreach (var effectId in Blueprint.Effects)
            yield return new EffectChain(Services.Effects(), effectId, initialTargets, Owner.Player, Owner)
                { Ability = this };
    }

    /// <summary>
    /// An entity a focus targets was destroyed: the focus is cancelled (as its player would), so a looping ability (e.g.
    /// a repair) doesn't go on with nothing to target, holding its owner's action. Not the focus whose own effects
    /// destroyed it (it finishes its execution as usual).
    /// </summary>
    protected override void AttachOwn(GameNotifications notifications)
        => notifications.Entities.EntityDestroyed += OnRegistryTargetDestroyed;

    protected override void DetachOwn(GameNotifications notifications)
        => notifications.Entities.EntityDestroyed -= OnRegistryTargetDestroyed;

    private void OnRegistryTargetDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        foreach (var focus in FocusQueue.Where(focus => focus.TargetEntity == entity.InstanceId
                                                        && ReferenceEquals(focus, _executing) is false).ToList())
            CancelActivation(ToActivationRequest(focus, false));
    }

    /// <summary>Not once the entity it was aimed at is gone either.</summary>
    public override bool StillStands(IAbilityFocus focus) => base.StillStands(focus)
        && (focus is not TargetFocus { TargetEntity: not null } targetFocus || TargetsOf(targetFocus).Entity is not null);

    public override TargetRequest ToActivationRequest(TargetFocus focus, bool forRequeue)
    {
        var (tile, entity) = TargetsOf(focus);
        return new TargetRequest
        {
            IsRequeued = forRequeue,
            UseConsumableResources = PaysConsumableCost(focus, forRequeue),
            Tile = tile,
            Entity = entity,
            EntityId = focus.TargetEntity
        };
    }

    /// <summary>
    /// Whether the focus still waits to execute: its targets are marked as targeted by this ability from its activation
    /// until it executes or is cancelled (an executed focus stays queued until the end of the action phase).
    /// </summary>
    public bool AwaitsExecution(TargetFocus focus)
    {
        var (tile, entity) = TargetsOf(focus);
        return tile?.TargetedBy.Contains(this) is true || entity?.TargetedBy.Contains(this) is true;
    }

    public (Tile? Tile, Entity? Entity) TargetsOf(TargetFocus focus)
    {
        var context = Services.Effects();
        var tile = focus.TargetTile is null ? null : context.Tiles.GetTile(focus.TargetTile);
        var entity = focus.TargetEntity is null ? null : context.Entities.GetById(focus.TargetEntity.Value);
        return (tile, entity);
    }

    private static IEnumerable<Vector2Int> GetTargetedPositions(Tile? tile, Entity? entity)
    {
        var positions = new HashSet<Vector2Int>();

        if (tile is not null)
            positions.Add(tile.Position);

        if (entity is not null)
            foreach (var position in entity.OccupyingPositions)
                positions.Add(position);

        return positions;
    }
}
