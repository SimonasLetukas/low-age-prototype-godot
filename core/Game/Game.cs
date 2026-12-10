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

    public ResourceLedger Resources { get; }
    public ResearchState Research { get; }
    public EntityRegistry Entities { get; } = new();

    /// <summary>
    /// The turn flow as this game's perspective sees it (driven by the turn game events).
    /// </summary>
    public TurnFlow<Actor> Turns { get; }

    /// <summary>The map; created when the game's map is (<see cref="CreateMap"/>).</summary>
    public GameMap? Map { get; private set; }

    private Func<IList<Actor>>? _getActorsSortedByInitiative;

    public Game(Data.Blueprint content, IReadOnlyList<Player> players, Player? perspective)
    {
        Content = content;
        Players = players;
        Perspective = perspective;
        Resources = new ResourceLedger(content, players);
        Research = new ResearchState(content, players);
        Turns = new TurnFlow<Actor>(
            () => _getActorsSortedByInitiative?.Invoke() ?? [],
            () => Entities.GetCandidates()
                .Select(entity => new CandidateEntity
                {
                    EntityId = entity.InstanceId,
                    OccupyingPositions = entity.OccupyingPositions.ToList(),
                })
                .ToList(),
            () => Perspective?.StableId 
                  ?? throw new InvalidOperationException("A game without a perspective has no turn requests."));
    }

    public GameMap CreateMap(LowAgeCommon.Vector2Int size)
    {
        MapSize = size;
        Map = new GameMap(size, Content);
        return Map;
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
                host.OnMapCreated(mapCreated);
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
                Map!.MoveUnit(unit, unitMoved.Path, host.MapView);
                return true;

            case AbilityExecutionRequestedEvent abilityExecutionRequested:
                ExecuteAbility(abilityExecutionRequested, host);
                return true;

            case EntityAttackedEvent entityAttacked:
                Attack(entityAttacked);
                return true;

            case EntityPlacedResponseEvent entityPlaced:
                host.PlaceEntity(entityPlaced);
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
    /// Executes the focus of the source actor's ability, then acknowledges the execution (the server waits for every
    /// peer's acknowledgement). An unknown actor or ability is skipped without acknowledgement.
    /// </summary>
    private void ExecuteAbility(AbilityExecutionRequestedEvent @event, IGameHost host)
    {
        if (Entities.GetById(@event.SourceActorId) is not Actor source)
            return;

        var ability = source.GetAbility(@event.AbilityId);
        if (ability is null)
            return;

        ability.Execute(@event.Focus);
        host.Send(new AbilityExecutionCompletedEvent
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
    public void SetInitiativeOrder(Func<IList<Actor>> getActorsSortedByInitiative)
        => _getActorsSortedByInitiative = getActorsSortedByInitiative;
}
