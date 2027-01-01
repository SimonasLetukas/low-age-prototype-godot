using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// One game as seen from one perspective: its session facts, players, resources, research, entities and map. Every
/// peer runs its own <see cref="Game"/>, built for its local player (the server's has no perspective), and all of
/// them apply the same game events. The game composes its state and rule components (<c>core/Game/Rules</c>: each
/// owns one area of the rules), dispatches game events to them (<see cref="Apply"/>) and sends this peer's requests
/// (<see cref="EventRequested"/>); <see cref="LocalPlayer"/> is what this peer's player can do. See
/// docs/claude/architecture.md, layering.
/// </summary>
public class Game : IGameSession
{
    public Guid GameId { get; set; }

    /// <summary>Set when the map is created.</summary>
    public Vector2Int MapSize { get; set; }

    /// <summary>Where the map was read from (kept in saves); set when the map is created.</summary>
    public string MapLocation { get; private set; } = "";

    /// <summary>The game's events in the order they are applied (and its loading state).</summary>
    public GameEventQueue Events { get; } = new();

    /// <summary>While a save loads, the game sends no requests (its events are already in the save).</summary>
    public bool LoadingSavedGame => Events.LoadingSavedGame;

    public Player? Perspective { get; }

    public IReadOnlyList<Player> Players { get; }

    /// <summary>The game's random source: every peer seeds it the same when the game finished initializing.</summary>
    public SharedRandom Random { get; } = SharedRandom.WithNewSeed();

    /// <summary>The content definitions the game is played with.</summary>
    public Data.Blueprint Content { get; }

    /// <summary>How the rules are played: this peer's own options until the session's arrive.</summary>
    public IGameOptions Options => _options;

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
                Host = new EffectHost(Content, Random, () => Map!, () => MapView!, CreateEntity, () => Movement,
                    () => Collisions, () => Entities)
            };
            Defeat.Listen(_effects);
            return _effects;
        }
    }

    /// <summary>
    /// Entities currently affected by each passive's periodic search (so passives of the same kind do not remove each
    /// other's effects).
    /// </summary>
    public Dictionary<Passive, HashSet<Entity>> TrackedEntitiesByPassive { get; } = [];

    /// <inheritdoc cref="GameWorld.NewEntityId"/>
    public Func<Guid> NewEntityId
    {
        get => _world.NewEntityId;
        set => _world.NewEntityId = value;
    }

    /// <inheritdoc cref="GameWorld.StartingPositions"/>
    public IReadOnlyList<LowAgeCommon.Vector2Int>? StartingPositions
    {
        get => _world.StartingPositions;
        set => _world.StartingPositions = value;
    }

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
        Notifications = Notifications,
        Options = Options,
        Map = () => Map
    };

    /// <summary>
    /// Time to save the game (at the start of each planning phase, not while a save loads); the engine writes it
    /// (<see cref="Save.Of"/>).
    /// </summary>
    public event Action SaveDue = delegate { };

    /// <summary>A new game event this peer sends (requests and acknowledgements; none while a save loads).</summary>
    public event Action<IGameEvent> EventRequested = delegate { };

    /// <summary>What the game's core objects listen to and request through.</summary>
    public GameNotifications Notifications { get; }

    /// <summary>What this peer's player can do (none on the server).</summary>
    public LocalPlayer? LocalPlayer { get; }

    /// <summary>The action phase's initiative order.</summary>
    public Initiative Initiative { get; }

    public Placement Placement { get; }
    public Movement Movement { get; }
    public Combat Combat { get; }
    public Destruction Destruction { get; }
    public Auras Auras { get; }
    public Collisions Collisions { get; }
    public LastingAreas LastingAreas { get; }
    public GameEventTriggers GameEventTriggers { get; }
    public Locks Locks { get; }
    public Masks Masks { get; }

    /// <summary>What entities, shapes and searches would cover (for showing what abilities and behaviours do).</summary>
    public Areas Areas { get; }
    public Vision Vision { get; }
    public PhaseIncome PhaseIncome { get; }
    public AbilityExecution AbilityExecution { get; }
    public Defeat Defeat { get; }

    /// <summary>Where each research of a player stands.</summary>
    public ResearchProgress ResearchProgress { get; }

    /// <summary>
    /// The happenings this peer's player saw, once <see cref="StartEventLog"/> started it (a game without a perspective
    /// has none).
    /// </summary>
    public EventLog? EventLog { get; private set; }

    /// <summary>This peer's player's statistics, published per turn.</summary>
    public Metrics Metrics { get; }

    private readonly GameOptionsInUse _options;
    private readonly GameWorld _world;
    private EffectContext? _effects;
    private AbilityServices? _abilityServices;
    private Func<IList<Actor>>? _getActorsSortedByInitiative;

    public Game(Data.Blueprint content, IReadOnlyList<Player> players, Player? perspective,
        IGameOptions? options = null)
    {
        Content = content;
        _options = new GameOptionsInUse(options ?? new GameOptions());
        Players = players;
        Perspective = perspective;
        Resources = new ResourceLedger(content, players, _options);
        Research = new ResearchState(content, players);
        Turns = new TurnFlow<Actor>(
            () => _getActorsSortedByInitiative?.Invoke() ?? Initiative!.GetActorsSortedByInitiative(),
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
            Request = SendRequest
        };
        var world = _world = new GameWorld
        {
            Content = content,
            Players = players,
            Perspective = perspective,
            Options = Options,
            Random = Random,
            Resources = Resources,
            Research = Research,
            Entities = Entities,
            Turns = Turns,
            LoadingSavedGame = () => LoadingSavedGame,
            Request = SendRequest,
            GetMap = () => Map,
            GetMapView = () => MapView,
            GetEffects = () => Effects,
            CreateEntity = CreateEntity
        };

        // Created in this order on purpose: handlers of the same notification run in subscription order (an added
        // unit's movement is restored before it is attached, then its cancellation is tracked; a placed entity is on
        // its tiles before doodads collide with it; auras act on a move before the doodads it entered; vision is seen
        // anew after collisions and before the phase's income)
        Initiative = new Initiative(world);
        Movement = new Movement(world, () => Collisions);
        Entities.Added += OnEntityAdded;
        Destruction = new Destruction(world);
        Placement = new Placement(world, () => Masks!);
        Auras = new Auras(world, TrackedEntitiesByPassive);
        Collisions = new Collisions(world);
        LastingAreas = new LastingAreas(world);
        GameEventTriggers = new GameEventTriggers(world);
        Locks = new Locks(world);
        Masks = new Masks(world);
        Vision = new Vision(world);
        PhaseIncome = new PhaseIncome(world);
        Combat = new Combat(world);
        AbilityExecution = new AbilityExecution(world);
        Defeat = new Defeat(world);
        Areas = new Areas(world);
        ResearchProgress = new ResearchProgress(world);
        Metrics = new Metrics(world, Defeat.IsDefeated, Vision.IsVisibleTo); // last: it only observes, after the rules
        LocalPlayer = perspective is null ? null : new LocalPlayer(perspective, world, Placement,
            Movement, Combat, Defeat, Vision);

        Turns.WhenPhaseStarted += OnWhenPhaseStarted;
        Turns.AfterInitiativeActionStarted += OnAfterInitiativeActionStarted;

        // The turn flow's requests and acknowledgements are this peer's requests too
        Turns.PlanningPhaseEndRequested += SendRequest;
        Turns.PlanningPhaseEndResolved += SendRequest;
        Turns.ActionEndRequested += SendRequest;
        Turns.ActionEndResolved += SendRequest;
    }

    /// <summary>Creates the game's map, shown by the view.</summary>
    public GameMap CreateMap(LowAgeCommon.Vector2Int size, IMapView view)
    {
        MapSize = size;
        Map = new GameMap(size, Content, Options, Players);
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
    /// Applies a game event to this game (every peer applies the same events in the same order): each rule component
    /// applies its part; the host shows the results. Then high ground and other lasting areas act on who came into
    /// or left them (<see cref="LowAgeCore.LastingAreas"/>), closing paths lock or open by who stands on them
    /// (<see cref="LowAgeCore.Locks"/>), the masks are where their providers give them
    /// (<see cref="LowAgeCore.Masks"/>), the triggers looking at the game once an event is over do
    /// (<see cref="LowAgeCore.GameEventTriggers"/>), and this peer's player loses if none of their entities is left on the
    /// map (<see cref="LowAgeCore.Defeat.CheckEntitiesLeft"/>). Meanwhile this peer's candidates are off the map, as they are
    /// on every other peer (<see cref="LowAgeCore.Placement.LiftCandidates"/>).
    /// </summary>
    /// <returns>False when the event is not applied by a game (e.g. requests only the server handles).</returns>
    public bool Apply(IGameEvent gameEvent, IGameHost host)
    {
        EventLog?.BeginEvent(gameEvent);
        if (IsOnlyForTheServer(gameEvent) is false)
            Placement.LiftCandidates();
        try
        {
            var applied = ApplyToRules(gameEvent, host);
            if (applied)
            {
                LastingAreas.Update();
                Locks.Update();
                Masks.Update();
                GameEventTriggers.Update();
                Masks.Update(); // a trigger may have taken a provider with it
                Defeat.CheckEntitiesLeft();
            }
            return applied;
        }
        finally
        {
            if (IsOnlyForTheServer(gameEvent) is false && gameEvent is not EntityPlacedResponseEvent)
                Placement.PutBack(); // not between the server's confirmations: each candidate waits for its own
            EventLog?.EndEvent();
        }
    }

    /// <summary>
    /// Starts logging what this peer's player sees happen (<see cref="EventLog"/>), before the game's first event; a
    /// game without a perspective logs nothing.
    /// </summary>
    public EventLog? StartEventLog()
    {
        if (EventLog is null && Perspective is not null)
            EventLog = new EventLog(_world, Perspective, Vision, AbilityExecution);
        return EventLog;
    }

    /// <summary>
    /// Whether no game applies the event, only the server does: it changes nothing on the map, so the candidates needn't
    /// leave it (at a game's start there is such an event for each of them, and lifting them all each time is slow).
    /// </summary>
    private static bool IsOnlyForTheServer(IGameEvent gameEvent) => gameEvent is ClientFinishedInitializingEvent
        or EntityPlacedRequestEvent or EntityCandidatePlacementCancelledEvent or PlanningPhaseEndedRequestEvent
        or PlanningPhaseEndResolvedEvent or ActionEndResolvedEvent or AbilityExecutionCompletedEvent;

    private bool ApplyToRules(IGameEvent gameEvent, IGameHost host)
    {
        switch (gameEvent)
        {
            case MapCreatedEvent mapCreated:
                MapLocation = mapCreated.MapLocation;
                CreateMap(mapCreated.MapSize, host.MapView).StartingAreas = mapCreated.StartingPositions;
                host.OnMapCreated(mapCreated);
                Map!.Initialize(mapCreated.Tiles);
                return true;

            case InitializationCompletedEvent initializationCompleted:
                Random.Set(initializationCompleted.RandomSeed);
                GameId = initializationCompleted.GameId;
                if (initializationCompleted.Options is { } sessionOptions)
                    _options.UseSessionOptions(sessionOptions);
                host.OnInitializationCompleted(initializationCompleted);
                LocalPlayer?.StartGame();
                return true;

            // Requested before the loss reached its peer or the server: the game no longer changes. Nor does whoever
            // gives up after the other did lose as well
            case UnitMovedAlongPathEvent or EntityPlacedResponseEvent or PlayerResignedEvent when Defeat.IsGameOver:
                return true;

            case UnitMovedAlongPathEvent unitMoved:
                Movement.Apply(unitMoved, host);
                LocalPlayer?.EndActionWithNothingToDo();
                return true;

            // Requested before the loss reached its peer, or by a passive firing after it: the game no longer changes
            case AbilityExecutionRequestedEvent lateExecution when Defeat.IsGameOver:
                AbilityExecution.Acknowledge(lateExecution);
                return true;

            case EntityAttackedEvent when Defeat.IsGameOver:
                return true;

            case AbilityExecutionRequestedEvent abilityExecutionRequested:
                AbilityExecution.Apply(abilityExecutionRequested);
                return true;

            case EntityAttackedEvent entityAttacked:
                Combat.Apply(entityAttacked);
                LocalPlayer?.EndActionWithNothingToDo();
                return true;

            case EntityPlacedResponseEvent entityPlaced:
                Placement.ApplyConfirmed(entityPlaced, host);
                return true;

            // The server doesn't know the game is over: it still ends the action or phase a loss came in
            case PlanningPhaseEndedResponseEvent or PlannedActionsEndedEvent or ActionPhaseStartedEvent
                or ActionEndedRequestEvent or ActionEndedResponseEvent when Defeat.IsGameOver:
                return true;

            case PlanningPhaseEndedResponseEvent planningPhaseEnded:
                Placement.CancelRejected(planningPhaseEnded.CancelledCandidateEntities);
                Turns.HandleEvent(planningPhaseEnded);
                return true;

            case PlannedActionsEndedEvent plannedActionsEnded:
                Turns.HandleEvent(plannedActionsEnded);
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
                Defeat.Apply(gameLost);
                Metrics.OnGameLost(gameLost, Defeat.IsGameOver);
                host.OnGameLost(gameLost);
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// The host's views of the map are ready (headless: right after the map was created): this peer tells the server
    /// it finished initializing (it starts the game once every peer did).
    /// </summary>
    public void ConfirmMapReady()
    {
        if (Perspective is not null)
            SendRequest(new ClientFinishedInitializingEvent(Perspective.StableId));
    }

    /// <summary>Replaces how the action phase's initiative order is decided (e.g. in tests).</summary>
    public void SetInitiativeOrder(Func<IList<Actor>> getActorsSortedByInitiative)
        => _getActorsSortedByInitiative = getActorsSortedByInitiative;

    private void SendRequest(IGameEvent gameEvent)
    {
        if (LoadingSavedGame is false)
            EventRequested(gameEvent);
    }

    private void OnWhenPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Planning) && LoadingSavedGame is false)
            SaveDue();
    }

    /// <summary>
    /// An actor that may do nothing (<see cref="LocalPlayer.HasNothingToDo"/>) has its action ended by its player's peer.
    /// </summary>
    private void OnAfterInitiativeActionStarted(Actor actor) => LocalPlayer?.EndActionWithNothingToDo();

    /// <summary>An added entity listens to the game.</summary>
    private void OnEntityAdded(Entity entity) => entity.Attach(Notifications);
}
