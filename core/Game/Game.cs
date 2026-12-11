using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// One game as seen from one perspective: its session facts, players, resources, research, entities and map. Every
/// peer runs its own <see cref="Game"/>, built for its local player (the server's has no perspective), and all of
/// them apply the same game events. See docs/claude/core-entity-model.md.
/// </summary>
public class Game : IGameSession
{
    public Guid GameId { get; set; }

    /// <summary>Set when the map is created.</summary>
    public Vector2Int MapSize { get; set; }

    public bool LoadingSavedGame { get; set; }

    public Player? Perspective { get; }

    public IReadOnlyList<Player> Players { get; }

    /// <summary>The content definitions the game is played with.</summary>
    public Data.Blueprint Content { get; }

    /// <summary>How the rules are played (this peer's choices).</summary>
    public IGameOptions Options { get; }

    public ResourceLedger Resources { get; }
    public ResearchState Research { get; }
    public EntityRegistry Entities { get; } = new();

    /// <summary>
    /// The turn flow as this game's perspective sees it (driven by the turn game events).
    /// </summary>
    public TurnFlow<Actor> Turns { get; }

    /// <summary>The map; created when the game's map is (<see cref="CreateMap"/>).</summary>
    public GameMap? Map { get; private set; }

    /// <summary>Shows the map's changes (given with the map).</summary>
    public IMapView? MapView { get; private set; }

    /// <summary>What effect chains of this game need (available once the map exists).</summary>
    public EffectContext Effects
    {
        get
        {
            if (_effects is not null)
                return _effects;

            _effects = new EffectContext
            {
                Content = Content,
                Resources = Resources,
                Research = Research,
                Entities = Entities,
                Tiles = Map!.Grid,
                MapSize = MapSize,
                Host = new EffectHost(Content)
            };
            _effects.GameLost += OnGameLost;
            return _effects;
        }
    }

    /// <summary>An effect made a player lose: this peer's player tells everyone.</summary>
    private void OnGameLost(Player player)
    {
        if (player.Equals(Perspective) is false)
            return;

        EventRequested(new GameLostEvent { PlayerStableId = player.StableId });
    }

    /// <summary>
    /// Entities currently affected by each passive's periodic search (so passives of the same kind do not remove each
    /// other's effects).
    /// </summary>
    public Dictionary<Passive, HashSet<Entity>> TrackedEntitiesByPassive { get; } = [];

    /// <summary>What the actors' abilities need from this game.</summary>
    public AbilityServices AbilityServices => _abilityServices ??= new AbilityServices
    {
        Resources = Resources,
        Research = Research,
        CurrentPhase = () => Turns.CurrentPhase,
        Effects = () => Effects,
        Perspective = () => Perspective,
        LoadingSavedGame = () => LoadingSavedGame,
        TrackedEntitiesByPassive = TrackedEntitiesByPassive,
        Notifications = Notifications
    };

    /// <summary>A new game event this peer sends (requests and acknowledgements).</summary>
    public event Action<IGameEvent> EventRequested = delegate { };

    /// <summary>What the game's core objects listen to and request through.</summary>
    public GameNotifications Notifications { get; }

    private EffectContext? _effects;
    private AbilityServices? _abilityServices;
    private Func<IList<Actor>>? _getActorsSortedByInitiative;
    private readonly InitiativeOrder _initiativeOrder;

    public Game(Data.Blueprint content, IReadOnlyList<Player> players, Player? perspective,
        IGameOptions? options = null)
    {
        Content = content;
        Options = options ?? new GameOptions();
        Players = players;
        Perspective = perspective;
        Resources = new ResourceLedger(content, players);
        Research = new ResearchState(content, players);
        _initiativeOrder = new InitiativeOrder(players);
        Turns = new TurnFlow<Actor>(
            () => _getActorsSortedByInitiative?.Invoke() ?? GetActorsSortedByInitiative(),
            () => Entities.GetCandidates()
                .Select(entity => new CandidateEntity
                {
                    EntityId = entity.InstanceId,
                    OccupyingPositions = entity.OccupyingPositions.ToList(),
                })
                .ToList(),
            () => Perspective?.StableId 
                  ?? throw new InvalidOperationException("A game without a perspective has no turn requests."));
        Notifications = new GameNotifications
        {
            Turns = Turns, 
            Entities = Entities, 
            Resources = Resources, 
            Effects = () => Effects,
            Map = () => Map ?? throw new InvalidOperationException("The game has no map yet."),
            Request = gameEvent => EventRequested(gameEvent)
        };
        Entities.Added += OnEntityAdded;
        Entities.EntityDestroyed += OnEntityDestroyed;
        Entities.EntityPlaced += OnEntityPlaced;
        Turns.PhaseStarted += OnPhaseStarted;
        Turns.ActionEnded += OnActionEnded;
        Resources.IncomeEffectTriggered += OnIncomeEffectTriggered;
    }

    /// <summary>Creates the game's map, shown by the view.</summary>
    public GameMap CreateMap(LowAgeCommon.Vector2Int size, IMapView view)
    {
        MapSize = size;
        Map = new GameMap(size, Content, Options);
        MapView = view;
        return Map;
    }

    /// <summary>
    /// Creates an entity of the game (its views are created when it is added) and sets it up: an actor's abilities
    /// and build progress, then its cost.
    /// </summary>
    public Entity CreateEntity(Data.Entity blueprint, Player player, Guid instanceId, IList<Payment> cost)
    {
        var entity = Entities.Create(blueprint, player, instanceId);
        if (entity is Actor actor)
            actor.Initialize(Content, AbilityServices);

        entity.SetCost(cost);
        return entity;
    }

    /// <summary>
    /// Applies a game event to this game (every peer applies the same events in the same order); the host does the
    /// parts that are not core yet and shows the results.
    /// </summary>
    /// <returns>False when the event is not applied by a game (e.g. requests only the server handles).</returns>
    public bool Apply(IGameEvent gameEvent, IGameHost host)
    {
        switch (gameEvent)
        {
            case MapCreatedEvent mapCreated:
                CreateMap(mapCreated.MapSize, host.MapView);
                host.OnMapCreated(mapCreated);
                Map!.Initialize(mapCreated.Tiles);
                return true;

            case InitializationCompletedEvent initializationCompleted:
                SharedRandom.Set(initializationCompleted.RandomSeed);
                GameId = initializationCompleted.GameId;
                host.OnInitializationCompleted(initializationCompleted);
                return true;

            case UnitMovedAlongPathEvent unitMoved:
                if (Entities.GetById(unitMoved.EntityInstanceId) is not Unit unit)
                    return true;

                host.OnUnitMoving(unit);
                Map!.MoveUnit(unit, unitMoved.Path, MapView!);
                return true;

            case AbilityExecutionRequestedEvent abilityExecutionRequested:
                ExecuteAbility(abilityExecutionRequested);
                return true;

            case EntityAttackedEvent entityAttacked:
                Attack(entityAttacked);
                return true;

            case EntityPlacedResponseEvent entityPlaced:
                PlaceEntity(entityPlaced, host);
                return true;

            case PlanningPhaseEndedResponseEvent planningPhaseEnded:
                CancelCandidates(planningPhaseEnded.CancelledCandidateEntities);
                Turns.HandleEvent(planningPhaseEnded);
                return true;

            case ActionPhaseStartedEvent actionPhaseStarted:
                Turns.HandleEvent(actionPhaseStarted);
                return true;

            case ActionEndedRequestEvent actionEndedRequest:
                Turns.HandleEvent(actionEndedRequest);
                return true;

            case ActionEndedResponseEvent actionEndedResponse:
                Turns.HandleEvent(actionEndedResponse);
                return true;

            case GameLostEvent gameLost:
                Lose(gameLost);
                host.OnGameLost(gameLost);
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// Whether the source can attack the target with an attack of the type: the target can be targeted by it and
    /// it has an action left for the attack.
    /// </summary>
    public ValidationResult ValidateAttack(Actor source, Entity target, AttackType attackType)
    {
        var canBeTargeted = target.CanBeTargetedBy(source, Options.AllowSameTeamCombat);
        if (canBeTargeted.IsValid is false)
            return canBeTargeted;

        return source.CanAttack(attackType)
            ? ValidationResult.Valid
            : ValidationResult.Invalid($"This unit has no action for a {attackType} attack.");
    }

    /// <summary>
    /// This peer's actor attacks the target: if valid, its passives react to the attack (e.g. on-hit effects) and the
    /// attack is requested from all peers.
    /// </summary>
    public ValidationResult RequestAttack(Actor source, Entity target, AttackType attackType)
    {
        var validation = ValidateAttack(source, target, attackType);
        if (validation.IsValid is false)
            return validation;

        foreach (var passive in source.Abilities.OfType<Passive>())
            passive.OnAttackExecuted(attackType, target);

        EventRequested(new EntityAttackedEvent
        {
            SourceId = source.InstanceId,
            TargetId = target.InstanceId,
            AttackType = attackType
        });
        return ValidationResult.Valid;
    }

    /// <summary>
    /// This peer's player cancels their candidate: it is destroyed (and its cancellation sent to the server).
    /// </summary>
    public void CancelCandidate(Entity entity)
    {
        if (entity.Lifecycle.IsCandidate is false || entity.Player.Equals(Perspective) is false)
            return;

        entity.Destroy(null);
    }

    /// <summary>
    /// The points the unit can move to with the movement it has left (this also prepares the path search from the
    /// unit, see <see cref="RequestMove"/>).
    /// </summary>
    public IList<MultipurposePathfinding.Point> GetAvailableMoves(Unit unit) => Map!.Pathfinding
        .GetAvailablePoints(unit.PrimaryPosition, unit.Movement.CurrentAmount, unit.IsOnHighGround, unit.Player.Team, 
            unit.Size.X)
        .ToList();

    /// <summary>
    /// This peer's unit moves to a point the caller chose among the reachable ones (<see cref="GetAvailableMoves"/>,
    /// or the tiles they cover for a larger unit): if it can move, the path there is requested from all peers.
    /// </summary>
    public ValidationResult RequestMove(Unit unit, MultipurposePathfinding.Point to)
    {
        if (unit.ActionEconomy.CanMove is false)
            return ValidationResult.Invalid("Can't move!");

        if (unit.PrimaryPosition.Equals(to.Position))
            return ValidationResult.Invalid("The target tile is outside of the available movement range.");

        GetAvailableMoves(unit);
        var path = Map!.Pathfinding.FindPath(to, unit.Player.Team, unit.Size.X).ToList();
        EventRequested(new UnitMovedAlongPathEvent(unit.InstanceId, path.Select(point => point.Id)));
        return ValidationResult.Valid;
    }

    /// <summary>
    /// This peer's entity becomes a candidate where it stands: its placement is requested from the server and it
    /// occupies its tiles meanwhile. An entity that is not validly placed is destroyed.
    /// </summary>
    /// <returns>Whether it became a candidate.</returns>
    public bool PlaceCandidate(Entity entity)
    {
        if (entity.TryBecomeCandidate() is false)
            return false;

        EventRequested(entity.ToPlacementRequest());
        MapView!.ShowCandidate(entity);
        MapView.ShowOccupation(entity, Map!.AddOccupation(entity));
        return true;
    }

    /// <summary>
    /// Places this peer's player's starting entities as candidates in their starting area (see
    /// <see cref="StartingPlacement"/>).
    /// </summary>
    public void PlaceStartingEntities(Area startingArea)
    {
        var player = Perspective ?? throw new InvalidOperationException("Only a player places starting entities.");
        var mapCenter = StartingPlacement.MapCenter(MapSize);
        var areaCenter = StartingPlacement.AreaCenter(startingArea);
        var facing = StartingPlacement.Facing(mapCenter, areaCenter);
        var orderedPositions = StartingPlacement.OrderedFarthestFromMapCenter(startingArea.ToVectors(), mapCenter, 
            areaCenter);

        var startingEntities = Content.Factions.First(x => x.Id.Equals(player.Faction)).StartingEntities;
        for (var i = 0; i < startingEntities.Count; i++)
        {
            var blueprint = GetEntityBlueprint(startingEntities[i]);
            var seedPosition = orderedPositions[i % orderedPositions.Count];
            PlaceStartingEntityUntilSuccessful(blueprint, player, seedPosition, facing, mapCenter, areaCenter);
        }
    }

    private void PlaceStartingEntityUntilSuccessful(Data.Entity blueprint, Player player, Vector2Int seedPosition,
        IsometricRotation facing, (float X, float Y) mapCenter, (float X, float Y) areaCenter)
    {
        if (TryPlaceStartingEntity(blueprint, player, seedPosition, facing))
            return;

        for (var radius = 1; radius < StartingPlacement.MaxPlacementRadius; radius++)
        {
            var positions = new Circle(radius, radius - 1).ToPositions(seedPosition, MapSize);
            foreach (var position in StartingPlacement.OrderedFarthestFromMapCenter(positions, mapCenter, areaCenter))
            {
                if (TryPlaceStartingEntity(blueprint, player, position, facing))
                    return;
            }
        }
    }

    private bool TryPlaceStartingEntity(Data.Entity blueprint, Player player, Vector2Int position, 
        IsometricRotation facing)
    {
        var entity = CreateEntity(blueprint, player, Guid.NewGuid(), []);
        entity.PrimaryPosition = position;
        entity.AddOnBuildBehaviour(BehaviourId.Shared.StartingEntityBuildable, Content, Resources);
        entity.DeterminePlacementValidity(Map!.Grid.GetHighestTiles(entity.OccupyingPositions), false, false, 
            Resources, Research, Content);
        if (entity is Actor actor)
            actor.RotateTo(facing);
        return PlaceCandidate(entity);
    }

    private Data.Entity GetEntityBlueprint(EntityId id) 
        => (Content.Entities.Units.FirstOrDefault(x => x.Id.Equals(id)) 
            ?? Content.Entities.Structures.FirstOrDefault(x => x.Id.Equals(id)) as Data.Entity) 
           ?? Content.Entities.Doodads.First(x => x.Id.Equals(id));

    /// <summary>
    /// The server confirmed an entity's placement: this peer's candidate is placed, or another player's entity is
    /// created (with its cost and rotation) and placed where the server decided.
    /// </summary>
    private void PlaceEntity(EntityPlacedResponseEvent @event, IGameHost host)
    {
        var entity = Entities.GetById(@event.InstanceId);
        var created = entity is null;
        if (entity is not null)
        {
            entity.CreationToken = @event.CreationToken;
        }
        else
        {
            var blueprint = Content.Entities.Units.Cast<Data.Entity>()
                .Concat(Content.Entities.Structures)
                .First(x => x.Id.Equals(@event.BlueprintId));
            var player = Players.First(p => p.StableId == @event.PlayerStableId);
            entity = CreateEntity(blueprint, player, @event.InstanceId, @event.Cost);
            if (entity is Actor actor)
                actor.RotateTo(@event.ActorRotation);
            entity.ForceCandidate(@event.MapPosition, @event.CreationToken);
        }

        var placed = entity.TryPlace();
        host.OnEntityPlaced(entity, placed || created);
    }

    /// <summary>
    /// An added entity listens to the game (a unit starts with its movement restored); this peer's candidates are
    /// cancelled with the server when destroyed.
    /// </summary>
    private void OnEntityAdded(Entity entity)
    {
        if (entity is Unit unit)
            unit.RestoreMovement();

        entity.Attach(Notifications);
        entity.Destroyed += OnEntityDestroyedAfterNotifications;
    }

    /// <summary>
    /// A destroyed candidate of this peer's player is cancelled with the server (after everyone was told about the
    /// destruction).
    /// </summary>
    private void OnEntityDestroyedAfterNotifications(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        entity.Destroyed -= OnEntityDestroyedAfterNotifications;
        if (entity.Lifecycle.IsCandidate is false || entity.Player.Equals(Perspective) is false)
            return;

        EventRequested(new EntityCandidatePlacementCancelledEvent
        {
            InstanceId = entity.InstanceId,
            PlayerStableId = entity.Player.StableId
        });
    }

    /// <summary>
    /// A destroyed entity first drops the units off the high ground it provided, then leaves its tiles; a destroyed
    /// actor leaves the turn flow.
    /// </summary>
    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (Map is not null && MapView is not null)
        {
            if (entity.ProvidesHighGround)
                DropToLowGround(entity.OccupyingPositions);

            MapView.HideOccupation(entity, Map.RemoveOccupation(entity));
        }

        if (entity is Actor actor)
            Turns.OnActorDestroyed(actor);
    }

    /// <summary>
    /// The entities on the high ground at these positions leave their tiles, drop to low ground (units take fall
    /// damage) and occupy the tiles below, unless the fall destroyed them.
    /// </summary>
    private void DropToLowGround(IList<Vector2Int> positions)
    {
        var dropped = new HashSet<Entity>();
        foreach (var position in positions)
        {
            if (Map!.Grid.GetTile(position, true) is not { } highGroundTile)
                continue;

            foreach (var occupant in highGroundTile.GetOccupants())
                dropped.Add(occupant);
        }

        foreach (var entity in dropped)
            MapView!.HideOccupation(entity, Map!.RemoveOccupation(entity));

        foreach (var entity in dropped)
        {
            if (entity is Unit unit)
                unit.DropToLowGround();

            MapView!.ShowDroppedToLowGround(entity);
            if (entity.Lifecycle.IsBeingDestroyed)
                continue;

            MapView.ShowOccupation(entity, Map!.AddOccupation(entity));
        }
    }

    /// <summary>
    /// The action phase starts with vision seen anew; then the phase's income is paid (the planning phase's income
    /// effects are executed).
    /// </summary>
    private void OnPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Action))
            UpdateVision();

        if (phase.Equals(TurnPhase.Planning))
            Resources.StartPlanningPhase(turn);
        if (phase.Equals(TurnPhase.Action))
            Resources.StartActionPhase();
    }

    private void OnIncomeEffectTriggered(Player player, EffectId effectId)
    {
        var chain = new EffectChain(Effects, effectId, [], player, null);
        if (chain.ValidateLast().IsValid)
            chain.ExecuteLast();
    }

    /// <summary>Every action ends with vision seen anew.</summary>
    private void OnActionEnded(Actor actor) => UpdateVision();

    /// <summary>Every actor's vision is seen anew (in the registry's order).</summary>
    private void UpdateVision()
    {
        if (Map is null || MapView is null)
            return;

        Map.UpdateVision(Entities.All.OfType<Actor>().ToList(), MapView);
    }

    /// <summary>A placed entity occupies its tiles.</summary>
    private void OnEntityPlaced(Entity entity) => MapView!.ShowOccupation(entity, Map!.AddOccupation(entity));

    /// <summary>
    /// Executes the focus of the source actor's ability, then acknowledges the execution (the server waits for every
    /// peer's acknowledgement). An unknown actor or ability is skipped without acknowledgement.
    /// </summary>
    private void ExecuteAbility(AbilityExecutionRequestedEvent @event)
    {
        if (Entities.GetById(@event.SourceActorId) is not Actor source)
            return;

        var ability = source.GetAbility(@event.AbilityId);
        if (ability is null)
            return;

        ability.Execute(@event.Focus);
        EventRequested(new AbilityExecutionCompletedEvent
        {
            PlayerStableId = Perspective!.StableId,
            AbilityExecutionRequestedEventId = @event.Id
        });
    }

    /// <summary>
    /// The player is defeated and their entities are destroyed.
    /// </summary>
    private void Lose(GameLostEvent @event)
    {
        var player = Players.First(p => p.StableId == @event.PlayerStableId);
        player.Defeated = true;

        foreach (var entity in Entities.All.ToList().Where(entity => entity.Player.Equals(player)))
            entity.Destroy(null);
    }

    /// <summary>
    /// The attacker uses its attack action on the target (neither may be being destroyed).
    /// </summary>
    private void Attack(EntityAttackedEvent @event)
    {
        if (Entities.GetById(@event.SourceId) is not Actor source || source.Lifecycle.IsBeingDestroyed)
            return;

        var target = Entities.GetById(@event.TargetId);
        if (target is null || target.Lifecycle.IsBeingDestroyed)
            return;

        source.ActionEconomy.Attacked(@event.AttackType);
        if (target is Actor actor)
            actor.ReceiveAttack(source, @event.AttackType, false);
    }

    /// <summary>
    /// Candidates the server rejected (e.g. overlapping another player's) are destroyed.
    /// </summary>
    private void CancelCandidates(IEnumerable<Guid> cancelledCandidates)
    {
        foreach (var id in cancelledCandidates)
        {
            var entity = Entities.GetById(id);
            if (entity is null || entity.Lifecycle.IsCandidate is false)
                continue;

            entity.Destroy(null);
        }
    }

    /// <summary>
    /// How the initiative queue of an action phase is built (until the initiative rules move here).
    /// </summary>
    /// <summary>
    /// The actors of the action phase in initiative order (rolled now, see <see cref="InitiativeOrder"/>); actors
    /// working on a planning-phase ability that consumes their action are skipped.
    /// </summary>
    public IList<Actor> GetActorsSortedByInitiative() => _initiativeOrder.Sort(
        Entities.All.OfType<Actor>(),
        actor => actor,
        actor => actor.WorkingOn.Any(ability => ability.ConsumesAction && ability.Timing.Equals(TurnPhase.Planning)),
        Options.DeterministicInitiative);

    /// <summary>Replaces how the action phase's initiative order is decided (e.g. in tests).</summary>
    public void SetInitiativeOrder(Func<IList<Actor>> getActorsSortedByInitiative)
        => _getActorsSortedByInitiative = getActorsSortedByInitiative;
}
