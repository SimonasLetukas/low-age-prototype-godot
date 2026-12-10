using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// An ability aimed at a tile or an entity within its target area: marks its target while a focus is queued and runs
/// its effects on the target when executed.
/// </summary>
public class Target : Ability, IClassFromBlueprint<Data.Target>
{
    public new Data.Target Blueprint { get; }

    public bool WholeMapIsTargeted => Blueprint.TargetArea is Data.Map;

    public Target(Data.Target blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <summary>Positions the owner can target from where it is.</summary>
    public IEnumerable<Vector2Int> GetTargetPositions() 
        => Blueprint.TargetArea.ToPositions(Owner, Services.Effects().MapSize);

    /// <param name="casterConsumesAction">Whether activating it takes the owner's ability action.</param>
    public ValidationResult ValidateActivation(Tile? tile, Entity? entity, bool isRequeued,
        bool useConsumableResources, bool casterConsumesAction) => AbilityValidator.With([
            new AbilityValidator.PlayerHasResearch
            {
                Research = Services.Research,
                Player = Owner.Player,
                ResearchNeeded = Blueprint.ResearchNeeded,
            },
            new AbilityValidator.CorrectTurnPhase
            {
                CurrentTurnPhase = Services.CurrentPhase(),
                RequiredTurnPhase = Blueprint.TurnPhase,
                IsRequeued = isRequeued
            },
            new AbilityValidator.ActorHasEnoughAction
            {
                ActionEconomy = Owner.ActionEconomy,
                ActionNeeded = casterConsumesAction,
                IsRequeued = isRequeued
            },
            new AbilityValidator.CooldownCompleted
            {
                Cooldown = Cooldown
            },
            new AbilityValidator.TargetWithinArea
            {
                AvailablePositions = GetTargetPositions(),
                TargetPositions = GetTargetedPositions(tile, entity)
            },
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = useConsumableResources,
                ConsumableCost = ConsumableCost,
                Player = Owner.Player
            },
            new AbilityValidator.EffectsValidatorsPass
            {
                Effects = GetEffects(tile, entity)
            }
        ])
        .Validate();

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

    public TargetFocus CreateFocus(Tile? tile, Entity? entity, AbilityReservationResult reservation) => new()
    {
        Requeued = false,
        Reservation = reservation,
        TargetEntity = entity?.InstanceId,
        TargetTile = tile?.Point
    };

    /// <summary>
    /// Whether the focus is paid; a focus of another player marks its targets here (its owner marked them when
    /// activating).
    /// </summary>
    public bool IsPaymentComplete(TargetFocus focus)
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
    /// Stops marking the targets, then executes the effects (when they still validate) and starts the cooldown.
    /// </summary>
    public void Execute(TargetFocus focus)
    {
        var (tile, entity) = TargetsOf(focus);
        if (focus.TargetEntity is not null)
            UnmarkTargeted(null, entity);
        if (focus.TargetTile is not null)
            UnmarkTargeted(tile, null);

        // After clearing the targeted-by marks: validation may check for this ability targeting
        var effects = GetEffects(tile, entity).ToList();
        var validationResult = AbilityValidator
            .With([new AbilityValidator.EffectsValidatorsPass { Effects = effects }])
            .Validate();

        if (validationResult.IsValid is false)
            return;

        foreach (var effect in effects)
            effect.ExecuteLast();

        StartCooldown();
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
            initialTargets.Add(entity);

        foreach (var effectId in Blueprint.Effects)
            yield return new EffectChain(Services.Effects(), effectId, initialTargets, Owner.Player, Owner);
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
