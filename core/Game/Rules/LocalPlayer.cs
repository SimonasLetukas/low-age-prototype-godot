using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// What this peer's player can do in the game: the entry point for the UI (and a bot). Each command validates it
/// as the rules require and requests the matching game event from all peers.
/// </summary>
public sealed class LocalPlayer(Player player, GameWorld world, Placement placement, Movement movement, 
    Combat combat, Defeat defeat, Vision vision)
{
    private readonly TurnFlow<Actor> turns = world.Turns;

    public Player Player { get; } = player;

    /// <summary>Whether the entity is the player's (nothing is treated as the player's).</summary>
    public bool Owns(Entity? entity) => entity is null || entity.Player.Equals(Player);

    /// <summary>The player can only act with their own entities, and not once the game is over.</summary>
    public ValidationResult CanActWith(Entity? entity) => defeat.IsGameOver
        ? GameIsOver
        : Owns(entity)
            ? ValidationResult.Valid
            : ValidationResult.Invalid("Cannot execute actions for another player.");

    /// <summary>Whether the player sees the entity (see <see cref="Vision.IsVisibleTo"/>).</summary>
    public bool Sees(Entity entity) => vision.IsVisibleTo(entity, Player);

    /// <summary>The player can only act on what they see.</summary>
    public ValidationResult CanTarget(Entity? entity) => entity is null || Sees(entity)
        ? ValidationResult.Valid
        : ValidationResult.Invalid("The target is not visible.");

    /// <summary>Moving and attacking need the actor's action (its turn in the action phase).</summary>
    public ValidationResult IsTurnOf(Actor actor) => actor.Equals(turns.ActorInAction)
        ? ValidationResult.Valid
        : ValidationResult.Invalid("It is not your turn!");

    /// <summary>
    /// Whether the player can use (or cancel) the ability now: it is the player's, in the ability's phase, and in the
    /// action phase during its owner's action.
    /// </summary>
    public bool CanUse(Ability ability)
    {
        if (defeat.IsGameOver || Owns(ability.Owner) is false)
            return false;

        if (turns.CurrentPhase.Equals(ability.Blueprint.TurnPhase) is false)
            return false;

        return ability.Blueprint.TurnPhase.Equals(TurnPhase.Action) is false 
               || ability.Owner.Equals(turns.ActorInAction);
    }

    /// <inheritdoc cref="Placement.PlaceCandidate"/>
    public bool PlaceCandidate(Entity entity) => placement.PlaceCandidate(entity);

    /// <inheritdoc cref="Placement.PlaceStartingEntities"/>
    public void PlaceStartingEntities(Area startingArea) => placement.PlaceStartingEntities(Player, startingArea);

    /// <summary>
    /// The game finished initializing: the player places their starting entities in their starting area and ends
    /// turn 0, which only initializes the game. Not while a save loads: its events already hold all of that.
    /// </summary>
    public void StartGame()
    {
        if (world.LoadingSavedGame())
            return;

        if (world.RequiredMap.StartingAreas.TryGetValue(Player.StableId, out var startingArea))
            PlaceStartingEntities(startingArea);
        EndTurn();
    }

    /// <inheritdoc cref="Placement.CancelCandidate"/>
    public void CancelCandidate(Entity entity) => placement.CancelCandidate(Player, entity);

    /// <inheritdoc cref="Movement.GetAvailableMoves"/>
    public IList<MultipurposePathfinding.Point> GetAvailableMoves(Unit unit) => movement.GetAvailableMoves(unit);

    /// <inheritdoc cref="Movement.GetMoveTargets"/>
    public IList<MultipurposePathfinding.Point> GetMoveTargets(Unit unit) => movement.GetMoveTargets(unit);

    /// <inheritdoc cref="Movement.RequestMove"/>
    public ValidationResult RequestMove(Unit unit, MultipurposePathfinding.Point to)
    {
        if (defeat.IsGameOver)
            return GameIsOver;

        var turn = IsTurnOf(unit);
        return turn.IsValid ? movement.RequestMove(unit, to) : turn;
    }

    /// <inheritdoc cref="Combat.ValidateAttack"/>
    public ValidationResult ValidateAttack(Actor source, Entity target, AttackType attackType)
    {
        var visible = CanTarget(target);
        return visible.IsValid ? combat.ValidateAttack(source, target, attackType) : visible;
    }

    /// <inheritdoc cref="Combat.RequestAttack"/>
    public ValidationResult RequestAttack(Actor source, Entity target, AttackType attackType)
    {
        if (defeat.IsGameOver)
            return GameIsOver;

        var turn = IsTurnOf(source);
        if (turn.IsValid is false)
            return turn;

        var visible = CanTarget(target);
        return visible.IsValid ? combat.RequestAttack(source, target, attackType) : visible;
    }

    /// <summary>
    /// Whether the player can end the turn now: the planning phase, or their own actor's action; not once the game
    /// is over.
    /// </summary>
    public ValidationResult CanEndTurn()
    {
        if (defeat.IsGameOver)
            return GameIsOver;

        if (turns.CurrentPhase.Equals(TurnPhase.Action)
            && (turns.ActorInAction is not { } actor || Owns(actor) is false))
            return ValidationResult.Invalid("Only the owner of the actor in action can end its action.");

        return ValidationResult.Valid;
    }

    /// <summary>The player is done with the current phase or their actor's action (see <see cref="CanEndTurn"/>).</summary>
    public ValidationResult EndTurn()
    {
        var canEndTurn = CanEndTurn();
        if (canEndTurn.IsValid)
            turns.RequestEnd();
        return canEndTurn;
    }

    /// <summary>Uses an instant ability now (paying its consumable cost now), when it can be used.</summary>
    public ValidationResult UseInstant(Instant ability) => CanUse(ability)
        ? ability.Activate(new InstantRequest { IsRequeued = false, UseConsumableResources = true }).Result
        : CannotUseNow;

    /// <summary>Cancels every activation of an active ability, when it can be used.</summary>
    public ValidationResult CancelActivations(Ability ability)
    {
        if (CanUse(ability) is false)
            return CannotUseNow;

        ability.CancelActivations();
        return ValidationResult.Valid;
    }

    /// <summary>
    /// Targets a tile and what stands on it with a targeted ability; an ability aimed at tiles
    /// (<see cref="Target.TargetsTiles"/>) gets the tile only.
    /// </summary>
    public ValidationResult UseTarget(Target ability, Tile? tile, Entity? entity)
    {
        if (ability.TargetsTiles)
            entity = null;

        var owner = CanActWith(ability.Owner);
        if (owner.IsValid)
            owner = CanTarget(entity);
        return owner.IsValid
            ? ability.Activate(new TargetRequest { IsRequeued = false, Tile = tile, Entity = entity }).Result
            : owner;
    }

    /// <summary>Helps building an entity that is already placed (its cost was paid when it was placed).</summary>
    public ValidationResult HelpBuild(Build ability, Entity? entity)
    {
        var owner = CanActWith(ability.Owner);
        if (owner.IsValid)
            owner = CanTarget(entity);
        return owner.IsValid
            ? ability.Activate(new BuildRequest
            {
                UseConsumableResources = false,
                EntityAlreadyPlaced = true,
                EntityToBuild = entity
            }).Result
            : owner;
    }

    /// <summary>Starts researching (paying its consumable cost now).</summary>
    public ValidationResult Research(Research ability, ResearchId researchId)
    {
        var owner = CanActWith(ability.Owner);
        return owner.IsValid
            ? ability.Activate(new ResearchRequest
            {
                IsRequeued = false,
                UseConsumableResources = true,
                ResearchId = researchId
            }).Result
            : owner;
    }

    /// <summary>
    /// Starts placing an entity to build with the ability: the entity (with the selection's cost) follows the cursor
    /// until confirmed or cancelled.
    /// </summary>
    public PlacementPreview BeginPlacement(Build ability, EntityId entityId)
    {
        var cost = ability.Selection.First(item => item.Name.Equals(entityId)).Cost;
        var entity = world.CreateEntity(world.EntityBlueprint(entityId), Player, Guid.NewGuid(), cost);
        entity.StartPlacement(ability.WholeMapIsTargeted);
        return new PlacementPreview(ability, entity, world);
    }

    /// <summary>
    /// Builds the previewed entity where it stands: the build ability is activated (paying the consumable cost) and
    /// the entity becomes a candidate; when it cannot become one, the activation is cancelled.
    /// </summary>
    public ValidationResult ConfirmPlacement(PlacementPreview preview)
    {
        var owner = CanActWith(preview.Ability.Owner);
        if (owner.IsValid is false)
            return owner;

        preview.DetermineValidity();
        var request = new BuildRequest
        {
            UseConsumableResources = true,
            EntityAlreadyPlaced = false,
            EntityToBuild = preview.Entity
        };
        var activation = preview.Ability.Activate(request).Result;
        if (activation.IsValid is false)
            return activation;

        if (placement.PlaceCandidate(preview.Entity))
            return ValidationResult.Valid;

        preview.Ability.CancelActivation(request);
        return ValidationResult.Invalid("Placement was not successful.");
    }

    /// <summary>Stops placing the previewed entity (it is destroyed).</summary>
    public void CancelPlacement(PlacementPreview preview) => preview.Entity.Destroy(null);

    private static ValidationResult CannotUseNow => ValidationResult.Invalid("This ability cannot be used now.");
    private static ValidationResult GameIsOver => ValidationResult.Invalid("The game is over.");
}
