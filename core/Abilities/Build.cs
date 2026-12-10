using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// An ability that builds entities from its selection: places a candidate (or helps building a placed one), pays
/// its consumable cost when activated, and advances its build progress each execution with the helpers' combined
/// efficiency until it is complete.
/// </summary>
public class Build : Ability, IClassFromBlueprint<Data.Build>
{
    public new Data.Build Blueprint { get; }

    public IList<Selection<EntityId>> Selection => Blueprint.Selection;

    public bool WholeMapIsTargeted => Blueprint.PlacementArea is Data.Map
                                      && Blueprint.UseWalkableTilesAsPlacementArea is false;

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

        return Blueprint.PlacementArea.ToPositions(Owner, Services.Effects().MapSize);
    }

    /// <summary>The build progress of an entity (null when it cannot be built).</summary>
    public static Buildable<Ability>? ProgressOf(Entity? entity) => entity?.CreationProgress;

    /// <param name="casterConsumesAction">Whether activating it takes the owner's ability action.</param>
    public ValidationResult ValidateActivation(Entity? entityToBuild, bool entityAlreadyPlaced, bool isRequeued,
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
            new AbilityValidator.BuildableEntityCanBePlaced
            {
                Entity = entityToBuild,
                AlreadyPlaced = entityAlreadyPlaced,
                Selection = Selection
            },
            new AbilityValidator.TargetWithinArea
            {
                AvailablePositions = GetTargetPositions(),
                TargetPositions = entityToBuild?.OccupyingPositions!
            },
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = useConsumableResources,
                ConsumableCost = GetCost(entityToBuild),
                Player = Owner.Player
            },
            new AbilityValidator.HelpApplicableAndAllowed<Ability>
            {
                Progress = ProgressOf(entityToBuild),
                Helper = this,
                HelpingAllowed = Blueprint.CanHelp,
                NonConsumableStockpile = GetNonConsumableStockpile(),
                IsRequeued = isRequeued
            }
        ])
        .Validate();

    /// <summary>
    /// The owner helps building the entity (unless there is nothing left to build, e.g. on another player's peer
    /// where a helper completed it just before).
    /// </summary>
    public void JoinAsHelper(Entity? entityToBuild)
    {
        if (entityToBuild is null || entityToBuild.Lifecycle.IsCompleted)
            return;

        ProgressOf(entityToBuild)!.AddHelper(this, Blueprint.HelpEfficiency);
    }

    /// <summary>
    /// Pays the selected entity's consumable cost (when it is to be used).
    /// </summary>
    /// <returns>What was paid.</returns>
    public IList<Payment> ReserveResources(Entity? entityToBuild, bool useConsumableResources)
    {
        if (useConsumableResources is false)
            return [];

        var consumableCost = Services.Resources.GetConsumableResources(GetCost(entityToBuild));
        Services.Resources.RequestPayment(Owner.Player, consumableCost, false);
        return consumableCost;
    }

    public BuildFocus CreateFocus(Entity entityToBuild, AbilityReservationResult reservation) => new()
    {
        Requeued = false,
        Reservation = reservation,
        EntityToBuildId = entityToBuild.InstanceId
    };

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
    public void PrepareExecution(BuildFocus focus)
        => focus.EfficiencyFactor = ProgressOf(EntityOf(focus))?.CalculateEfficiencyFactor([]);

    /// <summary>
    /// Advances the build progress (another player's builder joins as helper here); a missing entity or progress
    /// counts as complete.
    /// </summary>
    /// <returns>Whether the entity is complete.</returns>
    public bool AdvanceAndCheckCompleted(BuildFocus focus)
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
    public bool WasAlreadyCompleted(BuildFocus focus)
    {
        var entity = EntityOf(focus);
        return ProgressOf(entity) is null || entity!.Lifecycle.IsCompleted;
    }

    /// <summary>
    /// The building finished (the real work happened while advancing): clears the helpers.
    /// </summary>
    /// <returns>False when the entity is gone (the focus should just be dropped).</returns>
    public bool Finish(BuildFocus focus)
    {
        var entity = EntityOf(focus);
        if (entity is null)
            return false;

        ProgressOf(entity)?.ClearHelpers();
        return true;
    }

    public Entity? EntityOf(BuildFocus focus) => Services.Effects().Entities.GetById(focus.EntityToBuildId);

    private IList<Payment> GetCost(Entity? entityToBuild) => Selection
        .FirstOrDefault(s => s.Name.Equals(entityToBuild?.Blueprint.Id))?.Cost ?? [];

    private IList<Payment> GetNonConsumableStockpile() => Services.Resources.GetNonConsumableResources(
        Services.Resources.GetCurrentPlayerStockpile(Owner.Player));
}
