using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// <para>
/// The server's side of a game session (the peers' side is the core <see cref="Game"/>): it creates the map (assigning
/// the starting areas), waits until every player's peer initialized it, then completes the initialization with the
/// session's random seed and a game id, and coordinates the turns (<see cref="TurnCoordinator"/>).
/// </para>
/// <para>
/// Its decisions are raised as game events (<see cref="EventRaised"/>), except while a saved game is loading: then it
/// only follows the saved events, which already hold its decisions.
/// </para>
/// </summary>
public sealed class SessionCoordinator
{
    public event Action<IGameEvent> EventRaised = delegate { };

    /// <summary>The session's random source: it shuffles the starting areas, and its seed goes to every peer.</summary>
    public SharedRandom Random { get; }

    public TurnCoordinator Turns { get; }

    /// <summary>
    /// The session's gameplay options (the starting player's), sent to every peer when the initialization completes.
    /// </summary>
    public GameOptions? Options { get; set; }

    /// <summary>The game's id, once its initialization completed.</summary>
    public Guid? GameId { get; private set; }

    private readonly Func<IList<int>> _getPlayerStableIds;
    private readonly Func<bool> _loadingSavedGame;
    private readonly HashSet<int> _initializedPlayers = [];
    private bool _initializationCompleted;

    /// <param name="getPlayerStableIds">The players currently in the game.</param>
    /// <param name="loadingSavedGame">Whether a saved game is being loaded.</param>
    /// <param name="random">The session's random source (a new random seed by default).</param>
    public SessionCoordinator(Func<IList<int>> getPlayerStableIds, Func<bool> loadingSavedGame,
        SharedRandom? random = null)
    {
        _getPlayerStableIds = getPlayerStableIds;
        _loadingSavedGame = loadingSavedGame;
        Random = random ?? SharedRandom.WithNewSeed();
        Turns = new TurnCoordinator(getPlayerStableIds);
        Turns.EventRaised += Raise;
    }

    /// <summary>
    /// Creates the game's map: each player gets the starting area reserved for them, the others get the free areas in
    /// a random order.
    /// </summary>
    public void CreateMap(MapDefinition map)
    {
        var players = _getPlayerStableIds();
        var assigned = map.StartingAreas
            .Where(area => area.PlayerStableId is { } player && players.Contains(player))
            .ToDictionary(area => area.PlayerStableId!.Value, area => area.Area);

        var freeAreas = map.StartingAreas
            .Where(area => area.PlayerStableId is null)
            .Select(area => area.Area)
            .ToArray();
        Random.Shuffle(freeAreas);
        var shuffled = freeAreas.ToList();

        foreach (var player in players.Where(player => assigned.ContainsKey(player) is false))
        {
            if (shuffled.Count == 0)
                throw new InvalidOperationException($"The map '{map.Location}' has fewer starting areas than players.");

            assigned[player] = shuffled[0];
            shuffled.RemoveAt(0);
        }

        Raise(new MapCreatedEvent(map.Location, map.Size, assigned, map.Tiles));
    }

    /// <summary>Coordinates the session on a game event.</summary>
    /// <returns>False when the event needs no coordination.</returns>
    public bool HandleEvent(IGameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case ClientFinishedInitializingEvent clientFinishedInitializing:
                OnClientFinishedInitializing(clientFinishedInitializing);
                return true;
            case InitializationCompletedEvent initializationCompleted:
                _initializationCompleted = true;
                GameId = initializationCompleted.GameId;
                return true;
            case EntityPlacedRequestEvent entityPlacedRequest:
                Turns.HandleEvent(entityPlacedRequest);
                return true;
            case EntityCandidatePlacementCancelledEvent candidatePlacementCancelled:
                Turns.HandleEvent(candidatePlacementCancelled);
                return true;
            case PlanningPhaseEndedRequestEvent planningPhaseEndedRequest:
                Turns.HandleEvent(planningPhaseEndedRequest);
                return true;
            case ActionEndedRequestEvent actionEndedRequest:
                Turns.HandleEvent(actionEndedRequest);
                return true;
            case AbilityExecutionRequestedEvent abilityExecutionRequested:
                Turns.HandleEvent(abilityExecutionRequested);
                return true;
            case AbilityExecutionCompletedEvent abilityExecutionCompleted:
                Turns.HandleEvent(abilityExecutionCompleted);
                return true;
            case PlanningPhaseEndResolvedEvent planningPhaseEndResolved:
                Turns.HandleEvent(planningPhaseEndResolved);
                return true;
            case ActionEndResolvedEvent actionEndResolved:
                Turns.HandleEvent(actionEndResolved);
                return true;
            case PlannedActionsEndedEvent plannedActionsEnded:
                Turns.HandleEvent(plannedActionsEnded);
                return true;
            case ActionPhaseStartedEvent actionPhaseStarted:
                Turns.HandleEvent(actionPhaseStarted);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Once every player's peer initialized the map, the initialization completes (once) with the session's seed and
    /// a new game id.
    /// </summary>
    private void OnClientFinishedInitializing(ClientFinishedInitializingEvent @event)
    {
        _initializedPlayers.Add(@event.PlayerStableId);
        if (_initializationCompleted || _getPlayerStableIds().All(_initializedPlayers.Contains) is false)
            return;

        _initializationCompleted = true;
        Raise(new InitializationCompletedEvent
        {
            RandomSeed = Random.Seed,
            GameId = Guid.NewGuid(),
            Options = Options
        });
    }

    private void Raise(IGameEvent gameEvent)
    {
        if (_loadingSavedGame())
            return;

        EventRaised(gameEvent);
    }
}
