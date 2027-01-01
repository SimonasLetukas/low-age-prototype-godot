using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// What this peer's player can do in the game: the entry point for the UI (and a bot). Each command validates it
/// as the rules require and requests the matching game event from all peers. An actor of the player that must attack
/// (<see cref="Data.EntityModificationFlag.MustExecuteAttack"/>) can't end its action while it has a legal attack
/// (<see cref="LegalAttacks"/>), and its action is ended at once when it has neither a legal attack nor a move
/// (<see cref="EndActionWithNothingToDo"/>).
/// </summary>
public sealed class LocalPlayer(Player player, GameWorld world, Placement placement, Movement movement, 
    Combat combat, Defeat defeat, Vision vision)
{
    private readonly TurnFlow<Actor> turns = world.Turns;

    public Player Player { get; } = player;

    /// <summary>Whether the entity is the player's (nothing is treated as the player's).</summary>
    public bool Owns(Entity? entity) => entity is null || entity.Player.Equals(Player);

    /// <summary>
    /// The player can only act with their own entities, not once the game is over, nor after ending the turn or between
    /// two phases or actions (<see cref="TurnFlow{TActor}.TakesOrders"/>).
    /// </summary>
    public ValidationResult CanActWith(Entity? entity) => defeat.IsGameOver
        ? GameIsOver
        : Owns(entity) is false
            ? ValidationResult.Invalid("Cannot execute actions for another player.")
            : turns.TakesOrders
                ? ValidationResult.Valid
                : AlreadyEnded;

    /// <summary>Whether the player sees the entity (see <see cref="Vision.IsVisibleTo"/>).</summary>
    public bool Sees(Entity entity) => vision.IsVisibleTo(entity, Player);

    /// <summary>The player can only act on what they see.</summary>
    public ValidationResult CanTarget(Entity? entity) => entity is null || Sees(entity)
        ? ValidationResult.Valid
        : ValidationResult.Invalid("The target is not visible.");

    /// <summary>
    /// Moving and attacking need the actor's action (its turn in the action phase), which wasn't ended yet.
    /// </summary>
    public ValidationResult IsTurnOf(Actor actor) => actor.Equals(turns.ActorInAction) is false
        ? ValidationResult.Invalid("It is not your turn!")
        : turns.TakesOrders
            ? ValidationResult.Valid
            : AlreadyEnded;

    /// <summary>
    /// Whether it is the player's to use (or cancel) the ability now: it is theirs, in the ability's phase, and in the
    /// action phase during its owner's action. Not one standing in for an attack (<see cref="AttackOverride"/>), which
    /// only attacking uses. What the ability itself needs (its owner completed, its cost, its cooldown, …) it judges as
    /// it is activated, refusing with the reason.
    /// </summary>
    /// <remarks>
    /// Nor after ending the turn or between two phases or actions (<see cref="TurnFlow{TActor}.TakesOrders"/>).
    /// </remarks>
    public bool CanUse(Ability ability)
    {
        if (ability is AttackOverride)
            return false;

        if (defeat.IsGameOver || Owns(ability.Owner) is false || turns.TakesOrders is false)
            return false;

        if (turns.CurrentPhase.Equals(ability.Blueprint.TurnPhase) is false)
            return false;

        return ability.Blueprint.TurnPhase.Equals(TurnPhase.Action) is false 
               || ability.Owner.Equals(turns.ActorInAction);
    }

    /// <summary>
    /// Whether it is too late to plan with the ability in this planning phase (or to cancel what it plans), as the
    /// player already ended it. The next planning phase takes orders again.
    /// </summary>
    public bool IsTooLateToPlan(Ability ability) => turns.CurrentPhase.Equals(TurnPhase.Planning)
                                                    && ability.Blueprint.TurnPhase.Equals(TurnPhase.Planning)
                                                    && turns.TakesOrders is false;

    /// <summary>
    /// In the planning phase, the player's actors that could start something now and work on nothing yet: completed,
    /// with no ability activated nor worked on, and with a planning ability that is ready
    /// (<see cref="Ability.IsReady"/>) and, when it takes the actor's action, an ability action left. Passives are not
    /// started by the player. Not those the player put to sleep (<see cref="SleepOf"/>). Ordered as the game's entities
    /// are; none in the action phase, after the player ended the planning phase or once the game is over.
    /// </summary>
    public IList<Actor> ActorsWithPlanningAbilities()
    {
        if (defeat.IsGameOver || turns.CurrentPhase.Equals(TurnPhase.Planning) is false || turns.TakesOrders is false)
            return [];

        return world.Entities.All
            .OfType<Actor>()
            .Where(actor => actor.Player.Equals(Player)
                            && actor.Lifecycle.IsCompleted
                            && SleepOf(actor) is Sleep.None
                            && actor.WorkingOn.Count == 0
                            && actor.Abilities.Any(ability => ability.IsActivated) is false
                            && PlanningAbilitiesOf(actor).Any(ability => ability.IsReady
                                                                         && (ability.CasterConsumesAction is false
                                                                             || actor.ActionEconomy.CanUseAbilityAction)))
            .ToList();
    }

    #region Sleeping actors

    /// <summary>
    /// An actor of the player fell asleep or woke. Who sleeps is this player's own note of whom they don't want to be
    /// asked about: no rule looks at it, no other peer hears of it and no save keeps it.
    /// </summary>
    public event Action<Actor> SleepChanged = delegate { };

    private readonly HashSet<Guid> _asleepForGood = [];

    /// <summary>The turn in whose planning phase each actor was last put to sleep.</summary>
    private readonly Dictionary<Guid, int> _asleepInTurn = [];

    /// <summary>
    /// Whether the actor is left out of those that could start something
    /// (<see cref="ActorsWithPlanningAbilities"/>), and for how long.
    /// </summary>
    public Sleep SleepOf(Actor actor) => _asleepForGood.Contains(actor.InstanceId)
        ? Sleep.ForGood
        : _asleepInTurn.TryGetValue(actor.InstanceId, out var turn) && turn == turns.CurrentTurn
            ? Sleep.ThisTurn
            : Sleep.None;

    /// <summary>
    /// Whether sleep means anything to the actor: it is the player's, completed, and has an ability the player can start
    /// in the planning phase.
    /// </summary>
    public bool CanSleep(Actor actor) => actor.Player.Equals(Player)
                                         && actor.Lifecycle.IsCompleted
                                         && PlanningAbilitiesOf(actor).Any();

    /// <summary>
    /// The actor's next state of sleep: awake, asleep in this planning phase, asleep for good, awake again. Falling asleep
    /// cancels everything it is planning (refunded as any cancellation). Only while the player can plan.
    /// </summary>
    public ValidationResult ChangeSleep(Actor actor)
    {
        var owner = CanActWith(actor);
        if (owner.IsValid is false)
            return owner;

        if (CanSleep(actor) is false || turns.CurrentPhase.Equals(TurnPhase.Planning) is false)
            return ValidationResult.Invalid("Only who can plan something can sleep, in the planning phase.");

        if (SleepOf(actor) is Sleep.ForGood)
        {
            _asleepForGood.Remove(actor.InstanceId);
            _asleepInTurn.Remove(actor.InstanceId);
            SleepChanged(actor);
            return ValidationResult.Valid;
        }

        foreach (var ability in PlanningAbilitiesOf(actor).Where(ability => ability.IsActivated).ToList())
            CancelActivations(ability);

        if (SleepOf(actor) is Sleep.ThisTurn)
            _asleepForGood.Add(actor.InstanceId);
        else
            _asleepInTurn[actor.InstanceId] = turns.CurrentTurn;
        SleepChanged(actor);
        return ValidationResult.Valid;
    }

    /// <summary>
    /// The player is done with the actor they look at, if any, and goes on to the next one that could start something
    /// (<see cref="ActorsWithPlanningAbilities"/>; after the last one, the first): the actor left behind sleeps in this
    /// planning phase if it still could, otherwise (it works on something, or sleeps already) it stays as it is. None
    /// when nobody is left.
    /// </summary>
    public Actor? GoOnToNextActor(Actor? from)
    {
        var actors = ActorsWithPlanningAbilities();
        var index = from is null ? -1 : actors.IndexOf(from);
        if (index < 0)
            return actors.FirstOrDefault();

        _asleepInTurn[from!.InstanceId] = turns.CurrentTurn;
        SleepChanged(from);
        return actors.Count == 1 ? null : actors[(index + 1) % actors.Count];
    }

    private static IEnumerable<Ability> PlanningAbilitiesOf(Actor actor) => actor.Abilities.Where(ability =>
        ability is not Passive && ability.Blueprint.TurnPhase.Equals(TurnPhase.Planning));

    #endregion Sleeping actors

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
    /// <remarks>
    /// Refused once the player ended the planning phase: the server may be placing the candidate already, which would
    /// be refunded and placed nonetheless.
    /// </remarks>
    public ValidationResult CancelCandidate(Entity entity)
    {
        var owner = CanActWith(entity);
        if (owner.IsValid is false)
            return owner;

        if (entity.Lifecycle.IsCandidate is false)
            return ValidationResult.Invalid("Only what isn't placed yet can be cancelled.");

        placement.CancelCandidate(Player, entity);
        return ValidationResult.Valid;
    }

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

    /// <inheritdoc cref="Combat.ValidateAttack(Actor, Entity, AttackType)"/>
    public ValidationResult ValidateAttack(Actor source, Entity target, AttackType attackType)
    {
        var visible = CanTarget(target);
        return visible.IsValid ? combat.ValidateAttack(source, target, attackType) : visible;
    }

    /// <inheritdoc cref="Combat.RequestAttack(Actor, Entity, AttackType)"/>
    public ValidationResult RequestAttack(Actor source, Entity target, AttackType attackType)
    {
        if (defeat.IsGameOver)
            return GameIsOver;

        var turn = IsTurnOf(source);
        if (turn.IsValid is false)
            return turn;

        var visible = CanTarget(target);
        if (visible.IsValid is false)
            return visible;

        var result = combat.RequestAttack(source, target, attackType);
        if (source.OverrideOf(attackType) is { IsActivated: true })
            EndActionWithNothingToDo();
        return result;
    }

    /// <inheritdoc cref="Combat.RequestAttack(Actor, Tile, AttackType)"/>
    /// <remarks>
    /// Also a tile the player doesn't see (decided; as for any ability aimed at a tile, <see cref="UseTarget"/>), unless
    /// the actor must attack a unit.
    /// </remarks>
    public ValidationResult RequestAttack(Actor source, Tile target, AttackType attackType)
    {
        if (defeat.IsGameOver)
            return GameIsOver;

        var turn = IsTurnOf(source);
        if (turn.IsValid is false)
            return turn;

        if (MustAttack(source) && target.IsVisibleTo(Player) is false)
            return ValidationResult.Invalid("The target is not visible.");

        var result = Combat.RequestAttack(source, target, attackType);
        if (result.IsValid)
            EndActionWithNothingToDo();
        return result;
    }

    /// <summary>
    /// Whether the turn is the player's to end: the planning phase, or their own actor's action; not once the game is
    /// over.
    /// </summary>
    public ValidationResult HoldsTheTurn()
    {
        if (defeat.IsGameOver)
            return GameIsOver;

        if (turns.CurrentPhase.Equals(TurnPhase.Action)
            && (turns.ActorInAction is not { } actor || Owns(actor) is false))
            return ValidationResult.Invalid("Only the owner of the actor in action can end its action.");

        return ValidationResult.Valid;
    }

    /// <summary>
    /// Whether the player can end the turn now: it is theirs to end (<see cref="HoldsTheTurn"/>), and their actor in
    /// action, if it must attack, has no legal attack left.
    /// </summary>
    public ValidationResult CanEndTurn()
    {
        var holds = HoldsTheTurn();
        if (holds.IsValid is false)
            return holds;

        return turns.CurrentPhase.Equals(TurnPhase.Action) && turns.ActorInAction is { } actor
                                                           && MustAttack(actor) && LegalAttacks(actor).Count > 0
            ? ValidationResult.Invalid("This unit must attack.")
            : ValidationResult.Valid;
    }

    /// <summary>Whether the actor must attack in its action (<see cref="Data.EntityModificationFlag.MustExecuteAttack"/>).</summary>
    public static bool MustAttack(Actor actor) => actor.HasModificationFlag(Data.EntityModificationFlag.MustExecuteAttack);

    /// <summary>
    /// The attacks the actor can make now that the player would see land: with its melee or its ranged attack, while
    /// its action economy allows it, on a unit in that attack's reach (or what stands for one) the player sees and the
    /// actor's rules let it target (<see cref="Combat.ValidateAttack"/>); where an ability stands in for the attack, on
    /// one that ability can be used on.
    /// </summary>
    public IList<(Entity Target, AttackType AttackType)> LegalAttacks(Actor actor)
    {
        var legal = new List<(Entity, AttackType)>();
        if (world.Map is not { } map)
            return legal;

        foreach (var attackType in new[] { AttackType.Melee, AttackType.Ranged })
        {
            if (actor.CanAttack(attackType) is false)
                continue;

            // In the order of the attack's tiles, which every game of the same seed shares (unlike instance ids)
            foreach (var target in actor.GetAttackableTiles(attackType, map).SelectMany(tile => tile.GetOccupants())
                         .Distinct())
            {
                if (target.AimedAt.CountsAsUnit && Sees(target) && combat.ValidateAttack(actor, target, attackType).IsValid)
                    legal.Add((target, attackType));
            }
        }

        return legal;
    }

    /// <summary>
    /// The player's actor in action may do nothing (<see cref="HasNothingToDo"/>): its action is ended at once, as "Next"
    /// would. Run when an action starts
    /// and after each move and attack; never while a save loads (its events hold the end).
    /// </summary>
    public void EndActionWithNothingToDo()
    {
        if (world.LoadingSavedGame() || turns.CurrentPhase.Equals(TurnPhase.Action) is false
            || turns.ActorInAction is not { Lifecycle.IsBeingDestroyed: false } actor || HoldsTheTurn().IsValid is false
            || HasNothingToDo(actor) is false)
            return;

        turns.RequestEnd();
    }

    /// <summary>
    /// Whether the actor may do nothing, for any of these reasons: its action can hold nothing
    /// (<see cref="Actor.ActionHoldsNothing"/>, e.g. stunned after the action phase's order was rolled, or heating up for
    /// a blast), or it must attack and has neither a legal attack nor a move left.
    /// </summary>
    public bool HasNothingToDo(Actor actor) => actor.ActionHoldsNothing || MustAttackButCannot(actor);

    private bool MustAttackButCannot(Actor actor) => MustAttack(actor) && LegalAttacks(actor).Count == 0
                                                                       && CanMove(actor) is false;

    private bool CanMove(Actor actor) => actor is Unit unit && unit.ActionEconomy.CanMove
                                                            && movement.GetMoveTargets(unit)
                                                                .Any(point => point.Position != unit.PrimaryPosition);

    /// <summary>The player is done with the current phase or their actor's action (see <see cref="CanEndTurn"/>).</summary>
    public ValidationResult EndTurn()
    {
        var canEndTurn = CanEndTurn();
        if (canEndTurn.IsValid)
            turns.RequestEnd();
        return canEndTurn;
    }

    /// <summary>Whether the player can give up now (see <see cref="Defeat.CanResign"/>), not once the game is over.</summary>
    public ValidationResult CanResign() => defeat.IsGameOver ? GameIsOver : defeat.CanResign();

    /// <summary>The player gives up and loses the game (see <see cref="CanResign"/>).</summary>
    public ValidationResult Resign() => defeat.IsGameOver ? GameIsOver : defeat.Resign();

    /// <summary>Uses an instant ability now (paying its consumable cost now), when it can be used.</summary>
    public ValidationResult UseInstant(Instant ability) => CanUse(ability)
        ? ability.Activate(new InstantRequest { IsRequeued = false, UseConsumableResources = true }).Result
        : CannotUseNow;

    /// <summary>
    /// Switches a toggle the other way (on when it is off, paying its consumable cost now), when it can be used; the
    /// switch happens when its focus executes.
    /// </summary>
    public ValidationResult UseToggle(Toggle ability) => CanUse(ability)
        ? ability.Activate(new ToggleRequest { IsRequeued = false, UseConsumableResources = true }).Result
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
    /// (<see cref="Target.TargetsTiles"/>) gets the tile only. The entity must be seen, the tile needn't (decided; as for
    /// attacks aimed at tiles). One standing in for an attack is refused:
    /// <see cref="RequestAttack"/> uses it.
    /// </summary>
    public ValidationResult UseTarget(Target ability, Tile? tile, Entity? entity)
    {
        if (ability is AttackOverride)
            return ValidationResult.Invalid("This ability is used by attacking.");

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

    /// <summary>Starts researching (paying its consumable cost now), or goes on with what its player started.</summary>
    public ValidationResult Research(Research ability, ResearchId researchId)
    {
        var owner = CanActWith(ability.Owner);
        return owner.IsValid
            ? ability.Activate(new ResearchRequest
            {
                IsRequeued = false,
                UseConsumableResources = ability.IsStarted(researchId) is false,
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
        var entity = world.CreateEntity(world.EntityBlueprint(entityId), Player, world.NewEntityId(), cost);
        entity.StartPlacement(ability.WholeMapIsTargeted);
        return new PlacementPreview(ability, entity, world);
    }

    /// <summary>
    /// Builds the previewed entity where it stands: the build ability is activated (paying the consumable cost) and
    /// the entity becomes a candidate; when it cannot become one, the activation is cancelled. Refused once the player
    /// ended the planning phase: the server was told then where they place what, to find what overlaps.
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

    private ValidationResult CannotUseNow => turns.TakesOrders || defeat.IsGameOver
        ? ValidationResult.Invalid("This ability cannot be used now.")
        : AlreadyEnded;
    private ValidationResult AlreadyEnded => ValidationResult.Invalid(turns.CurrentPhase.Equals(TurnPhase.Planning)
        ? "Nothing can be ordered or cancelled after ending the turn."
        : "This action has already ended.");
    private static ValidationResult GameIsOver => ValidationResult.Invalid("The game is over.");
}
