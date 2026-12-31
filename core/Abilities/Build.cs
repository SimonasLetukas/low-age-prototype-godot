using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// An ability that builds entities from its selection: places a candidate (or helps building a placed one), pays
/// its consumable cost when activated, and advances its build progress each execution with the helpers' combined
/// efficiency until it is complete.
/// </summary>
public class Build : ActiveAbility<BuildRequest, BuildFocus>, IClassFromBlueprint<Data.Build>
{
    public new Data.Build Blueprint { get; }

    public IList<Selection<EntityId>> Selection => Blueprint.Selection;

    public bool WholeMapIsTargeted => Blueprint.PlacementArea is Data.Map
                                      && Blueprint.UseWalkableTilesAsPlacementArea is false;

    public override bool CasterConsumesAction => Blueprint.CasterConsumesAction;

    public Build(Data.Build blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <summary>
    /// Where the owner can build: its walkable tiles (for a structure building into itself) or its placement area.
    /// </summary>
    public IEnumerable<Vector2Int> GetTargetPositions()
    {
        if (Blueprint.UseWalkableTilesAsPlacementArea && Owner is Structure structure)
            return structure.Footprint.WalkablePositionsAt(structure.PrimaryPosition);

        return GetTargetTiles()?.Select(tile => tile.Position).Distinct()
               ?? Blueprint.PlacementArea.ToPositions(Owner, Services.Effects().MapSize);
    }

    /// <summary>
    /// The tiles the owner can build on from where it is, at their levels, when its placement area is an attack's reach
    /// (<see cref="Data.AttackReach"/>; an entity is placed where one of its tiles is one of them); null for any other
    /// area (see <see cref="GetTargetPositions"/>).
    /// </summary>
    public IList<Tile>? GetTargetTiles() => Blueprint.UseWalkableTilesAsPlacementArea
        ? null
        : ReachedTiles(Blueprint.PlacementArea);

    /// <summary>
    /// Whether the selection item can be chosen: not while research is played and the player lacks research it needs,
    /// nor when it greys out once it exists and the player already has one (being placed, built or completed).
    /// </summary>
    public bool IsSelectable(EntityId entityId)
    {
        var item = Selection.First(x => x.Name.Equals(entityId));
        return MissingResearchFor(item).Any() is false
               && (item.GrayOutIfAlreadyExists is false || PlayerHasOne(entityId) is false);
    }

    /// <summary>Whether the owner's player can pay what placing the selection item takes at once.</summary>
    public bool CanAfford(EntityId entityId) => CanPay(Selection.First(x => x.Name.Equals(entityId)).Cost);

    /// <summary>Whether the owner's player has an entity of the blueprint (a candidate, placed or completed).</summary>
    public bool PlayerHasOne(EntityId entityId) => Services.Effects().Entities.All.Any(entity =>
        entity.Player.Equals(Owner.Player)
        && entity.Blueprint.Id.Equals(entityId)
        && entity.Lifecycle.State is not EntityLifecycleState.InPlacement
        && entity.Lifecycle.IsBeingDestroyed is false);

    /// <summary>The build progress of an entity (null when it cannot be built).</summary>
    public static Buildable<Ability>? ProgressOf(Entity? entity) => entity?.CreationProgress;

    public override ValidationResult ValidateActivation(BuildRequest request) => AbilityValidator.With([
            new AbilityValidator.ActorIsCompleted
            {
                Actor = Owner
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
            new AbilityValidator.ActorHasEnoughAction
            {
                ActionEconomy = Owner.ActionEconomy,
                AllowedAfterMoving = Blueprint.AllowedAfterMoving,
                ActionNeeded = CasterConsumesAction,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.PlayerHasResearch
            {
                Research = Services.Research,
                Player = Owner.Player,
                ResearchNeeded = request.EntityAlreadyPlaced || ItemOf(request) is not { } item
                    ? []
                    : MissingResearchFor(item)
            },
            new AbilityValidator.SelectionDoesNotExistYet
            {
                GreyedOutIfAlreadyExists = ItemOf(request)?.GrayOutIfAlreadyExists ?? false,
                AlreadyExists = request.EntityToBuild is { } entity && PlayerHasOne(entity.Blueprint.Id),
                IsRequeued = request.IsRequeued || request.EntityAlreadyPlaced
            },
            new AbilityValidator.BuildableEntityCanBePlaced
            {
                Entity = request.EntityToBuild,
                AlreadyPlaced = request.EntityAlreadyPlaced,
                Selection = Selection
            },
            GetTargetTiles() is { } reached
                ? new AbilityValidator.TargetWithinTiles
                {
                    AvailableTiles = reached,
                    TargetTiles = request.EntityToBuild is { } built && Services.Map() is { } map
                        ? map.Grid.GetHighestTiles(built.OccupyingPositions).OfType<Tile>()
                        : []
                }
                : new AbilityValidator.TargetWithinArea
                {
                    AvailablePositions = GetTargetPositions(),
                    TargetPositions = request.EntityToBuild?.OccupyingPositions!
                },
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = request.UseConsumableResources,
                ConsumableCost = GetCost(request.EntityToBuild),
                Player = Owner.Player
            },
            new AbilityValidator.HelpApplicableAndAllowed<Ability>
            {
                Progress = ProgressOf(request.EntityToBuild),
                Helper = this,
                HelpingAllowed = Blueprint.CanHelp,
                NonConsumableStockpile = GetNonConsumableStockpile(),
                IsRequeued = request.IsRequeued
            }
        ])
        .Validate();

    /// <summary>
    /// The owner helps building the entity (unless there is nothing left to build, e.g. on another player's peer
    /// where a helper completed it just before).
    /// </summary>
    public override AbilityReservationResult HandleReservation(BuildRequest request)
    {
        var entityToBuild = request.EntityToBuild;
        if (entityToBuild is not null && entityToBuild.Lifecycle.IsCompleted is false)
            ProgressOf(entityToBuild)!.AddHelper(this, Blueprint.HelpEfficiency);

        return base.HandleReservation(request);
    }

    /// <summary>
    /// Pays the selected entity's consumable cost (when it is to be used).
    /// </summary>
    /// <returns>What was paid.</returns>
    protected override IList<Payment> ReserveResources(BuildRequest request)
    {
        if (request.UseConsumableResources is false)
            return [];

        var consumableCost = Services.Resources.GetConsumableResources(GetCost(request.EntityToBuild));
        Services.Resources.RequestPayment(Owner.Player, consumableCost, false);
        return consumableCost;
    }

    protected override BuildFocus CreateFocus(BuildRequest request, AbilityReservationResult reservation) => new()
    {
        Requeued = false,
        Reservation = reservation,
        EntityToBuildId = request.EntityToBuild!.InstanceId
    };

    /// <summary>
    /// The owner leaves the entity; what this peer alone paid goes back: a candidate nobody builds anymore, or a
    /// reservation that the other peers didn't pay yet (they pay it when the execution arrives).
    /// </summary>
    public override void CancelActivation(BuildRequest request)
    {
        var entityToBuild = request.EntityToBuild;
        if (entityToBuild is null)
            return;

        var costOfDestroyedEntity = Leave(entityToBuild);

        var focus = FocusQueue.FirstOrDefault(f => f.EntityToBuildId.Equals(entityToBuild.InstanceId));
        if (focus is not null)
        {
            // A reservation only this peer paid (e.g. its owner died when its planned action started) goes back,
            // as the other peers never paid it
            if (costOfDestroyedEntity.Count != 0)
                RefundResources(costOfDestroyedEntity);
            else if (IsPaidByEveryPeer(focus) is false && focus.Reservation.ReservedConsumableResources.Any())
                RefundResources(focus.Reservation.ReservedConsumableResources);

            RemoveFocus(focus);
        }

        if (FocusQueue.Any() is false)
            RefundAction();
    }

    /// <summary>It helps building the entity in the other's place, as efficiently.</summary>
    protected override void OnFocusTakenOver(BuildFocus focus, Ability from)
    {
        if (ProgressOf(EntityOf(focus)) is not { } progress || progress.Helpers.TryGetValue(from, out var efficiency) is false)
            return;

        progress.AddHelper(this, efficiency);
        progress.RemoveHelper(from);
    }

    /// <summary>An entity being built was destroyed: its focuses are cancelled.</summary>
    protected override void AttachOwn(GameNotifications notifications)
        => notifications.Entities.EntityDestroyed += OnRegistryBuiltEntityDestroyed;

    protected override void DetachOwn(GameNotifications notifications)
        => notifications.Entities.EntityDestroyed -= OnRegistryBuiltEntityDestroyed;

    private void OnRegistryBuiltEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
        => OnBuiltEntityDestroyed(entity);

    public void OnBuiltEntityDestroyed(Entity entity)
    {
        foreach (var focus in FocusQueue.ToList())
        {
            if (focus.EntityToBuildId.Equals(entity.InstanceId) is false)
                continue;

            CancelActivation(ToActivationRequest(focus, false));
        }
    }

    /// <summary>Not once the entity it builds is gone either.</summary>
    public override bool StillStands(IAbilityFocus focus) => base.StillStands(focus)
        && (focus is not BuildFocus buildFocus || EntityOf(buildFocus) is not null);

    /// <summary>
    /// The owner stops helping; a candidate nobody helps anymore is destroyed.
    /// </summary>
    /// <returns>The cost to refund for a destroyed candidate (otherwise nothing).</returns>
    public IList<Payment> Leave(Entity entityToBuild)
    {
        var progress = ProgressOf(entityToBuild);
        progress?.RemoveHelper(this);

        if (entityToBuild.Lifecycle.IsCandidate && progress is not null && progress.Helpers.Count == 0)
        {
            // No one is working on this anymore
            entityToBuild.Destroy(null);
            return progress.TotalCost;
        }

        return [];
    }

    /// <summary>
    /// Fixes the helpers' combined efficiency for the execution (so every peer advances by the same step).
    /// </summary>
    public override void RequestExecution(BuildFocus focus)
    {
        focus.EfficiencyFactor = ProgressOf(EntityOf(focus))?.CalculateEfficiencyFactor([]);
        base.RequestExecution(focus);
    }

    /// <summary>
    /// Advances the build progress (another player's builder joins as helper here); a missing entity or progress
    /// counts as complete.
    /// </summary>
    /// <returns>Whether the entity is complete.</returns>
    public override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(BuildFocus focus)
    {
        var entity = EntityOf(focus);
        var progress = ProgressOf(entity);
        if (entity is null || progress is null)
            return true;

        if (focus.Reservation.IsReservedFor(Services.Perspective()!) is false)
            progress.AddHelper(this, Blueprint.HelpEfficiency);

        progress.UpdateProgress(GetNonConsumableStockpile(), focus.EfficiencyFactor);

        return entity.Lifecycle.IsCompleted;
    }

    /// <summary>Relevant for helpers: the entity was completed (or is gone) meanwhile.</summary>
    public override bool WasAlreadyCompleted(BuildFocus focus)
    {
        var entity = EntityOf(focus);
        return ProgressOf(entity) is null || entity!.Lifecycle.IsCompleted;
    }

    /// <summary>
    /// The building finished (the real work happened while advancing): clears the helpers.
    /// </summary>
    public override void ExecuteFocus(BuildFocus focus)
    {
        var entity = EntityOf(focus);
        if (entity is null)
        {
            RemoveFocus(focus); // The entity is gone, best to move on
            return;
        }

        ProgressOf(entity)?.ClearHelpers();
    }

    public override BuildRequest ToActivationRequest(BuildFocus focus, bool forRequeue) => new()
    {
        IsRequeued = forRequeue,
        UseConsumableResources = forRequeue is false && focus.Reservation.ReservedConsumableResources.Any(),
        EntityAlreadyPlaced = true,
        EntityToBuild = EntityOf(focus)
    };

    public Entity? EntityOf(BuildFocus focus) => Services.Effects().Entities.GetById(focus.EntityToBuildId);

    private Selection<EntityId>? ItemOf(BuildRequest request)
        => Selection.FirstOrDefault(s => s.Name.Equals(request.EntityToBuild?.Blueprint.Id));

    private IList<Payment> GetCost(Entity? entityToBuild) => Selection
        .FirstOrDefault(s => s.Name.Equals(entityToBuild?.Blueprint.Id))?.Cost ?? [];

    private IList<Payment> GetNonConsumableStockpile() => Services.Resources.GetNonConsumableResources(
        Services.Resources.GetCurrentPlayerStockpile(Owner.Player));
}
