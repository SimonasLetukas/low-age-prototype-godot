namespace LowAgeCore;

/// <summary>
/// <para>
/// The server's side of the turn flow (see <see cref="TurnFlow{TActor}"/> for a peer's side). It decides when the
/// planning phase, the start of the action phase and each action end, waiting until every player asked or
/// acknowledged and every ability execution finished on every peer:
/// </para>
/// <list type="bullet">
/// <item>Once every player requested the end of the planning phase, it confirms the planned entity placements
/// (except candidates whose positions overlap another player's candidate, those are cancelled, starting entities
/// alike: decided, real maps keep start areas apart) and ends the planning phase.</item>
/// <item>Once every player resolved the end of the planning phase, it ends the planned actions (every planned
/// ability was executed by then); once every player resolved that, it starts the action phase.</item>
/// <item>Once every player resolved the end of an action, it starts the next one.</item>
/// </list>
/// <para>
/// The decisions are raised as game events with <see cref="EventRaised"/>. It also follows its decisions when they come
/// back (e.g. from a loaded save, while nothing is raised), so a save from before the planned actions were ended by an
/// event of their own continues where it left off.
/// </para>
/// </summary>
public sealed class TurnCoordinator
{
    public event Action<IGameEvent> EventRaised = delegate { };

    private readonly Func<IList<int>> _getPlayerStableIds;
    
    private readonly List<EntityPlacedRequestEvent> _pendingEntityPlacedRequests = [];
    private readonly List<PlanningPhaseEndedRequestEvent> _planningPhaseEndedEventsByTurn = [];
    private int _entityCreationTokenCounter;
    private readonly Dictionary<Guid, List<int>> _pendingPlayersByAbilityExecutions = [];
    private List<int> _playersPendingPlanningPhaseEndResolution = [];
    private List<int> _playersPendingActionEndResolution = [];
    private List<int> _playersPendingPlannedActionsEndResolution = [];
    private bool _plannedActionsEnding;
    private bool _planningPhaseResolved = true;
    private int _turn;
    private Guid? _actorInAction;

    /// <param name="getPlayerStableIds">The players currently in the game.</param>
    public TurnCoordinator(Func<IList<int>> getPlayerStableIds)
    {
        _getPlayerStableIds = getPlayerStableIds;
    }

    public void HandleEvent(EntityPlacedRequestEvent @event)
    {
        _pendingEntityPlacedRequests.Add(@event);
    }

    public void HandleEvent(EntityCandidatePlacementCancelledEvent @event)
    {
        var placedRequest = _pendingEntityPlacedRequests.FirstOrDefault(r =>
            r.InstanceId.Equals(@event.InstanceId) && r.PlayerStableId.Equals(@event.PlayerStableId));

        if (placedRequest is null)
            return;

        _pendingEntityPlacedRequests.Remove(placedRequest);
    }

    public void HandleEvent(PlanningPhaseEndedRequestEvent @event)
    {
        var existingRequestFromThisPlayer = _planningPhaseEndedEventsByTurn.FirstOrDefault(x => 
            x.PlayerStableId.Equals(@event.PlayerStableId));
        if (existingRequestFromThisPlayer != null)
            _planningPhaseEndedEventsByTurn.Remove(existingRequestFromThisPlayer);
        
        _planningPhaseEndedEventsByTurn.Add(@event);
        
        if (_planningPhaseEndedEventsByTurn.Count != _getPlayerStableIds().Count)
            return;

        var cancelledCandidates = GetCancelledCandidates(_planningPhaseEndedEventsByTurn).ToHashSet();

        foreach (var entityPlacedResponse in _pendingEntityPlacedRequests
                     .Where(request => cancelledCandidates.Contains(request.InstanceId) is false)
                     .Select(request => EntityPlacedResponseEvent.From(request, ++_entityCreationTokenCounter)))
        {
            EventRaised(entityPlacedResponse);
        }

        _pendingEntityPlacedRequests.Clear();
        _planningPhaseEndedEventsByTurn.Clear();

        _pendingPlayersByAbilityExecutions.Clear();
        _playersPendingPlanningPhaseEndResolution = _getPlayerStableIds().ToList();
        _planningPhaseResolved = false;
        
        _turn = @event.Turn;
        
        EventRaised(new PlanningPhaseEndedResponseEvent
        {
            CancelledCandidateEntities = cancelledCandidates.ToList()
        });
    }

    public void HandleEvent(ActionEndedRequestEvent @event)
    {
        _pendingPlayersByAbilityExecutions.Clear();
        _playersPendingActionEndResolution = _getPlayerStableIds().ToList();
        
        _actorInAction = @event.ActorInAction;
    }

    public void HandleEvent(AbilityExecutionRequestedEvent @event)
    {
        _pendingPlayersByAbilityExecutions[@event.Id] = _getPlayerStableIds().ToList();
    }
    
    public void HandleEvent(AbilityExecutionCompletedEvent @event)
    {
        _pendingPlayersByAbilityExecutions
            .GetValueOrDefault(@event.AbilityExecutionRequestedEventId)? // In niche cases could already be cleared
            .Remove(@event.PlayerStableId);
        
        if (_planningPhaseResolved)
        {
            StartNextAction();
            return;
        }
        
        StartActionPhase();
    }
    
    public void HandleEvent(PlanningPhaseEndResolvedEvent @event)
    {
        if (_planningPhaseResolved)
            return;
        
        _playersPendingPlanningPhaseEndResolution.Remove(@event.PlayerStableId);

        StartActionPhase();
    }
    
    public void HandleEvent(ActionEndResolvedEvent @event)
    {
        if (_planningPhaseResolved is false)
        {
            if (_plannedActionsEnding is false)
                return;

            _playersPendingPlannedActionsEndResolution.Remove(@event.PlayerStableId);
            StartActionPhase();
            return;
        }

        _playersPendingActionEndResolution.Remove(@event.PlayerStableId);
        
        StartNextAction();
    }

    /// <summary>
    /// The server's end of the planned actions came back (e.g. from a loaded save): it waits for their resolution.
    /// </summary>
    public void HandleEvent(PlannedActionsEndedEvent @event)
    {
        if (_planningPhaseResolved is false && _plannedActionsEnding is false)
            WaitForPlannedActionsEnd();
    }

    /// <summary>The action phase's start came back (e.g. from a loaded save): the planning phase is resolved.</summary>
    public void HandleEvent(ActionPhaseStartedEvent @event)
    {
        _planningPhaseResolved = true;
        _plannedActionsEnding = false;
        _playersPendingPlannedActionsEndResolution = [];
    }

    /// <summary>
    /// After every player resolved the end of the planning phase and every execution completed, the planned actions
    /// end; once every player resolved that (and its executions completed), the action phase starts.
    /// </summary>
    private void StartActionPhase()
    {
        if (_playersPendingPlanningPhaseEndResolution.Count > 0
            || AllPlayersCompletedAbilityExecution() is false)
            return;

        if (_plannedActionsEnding is false)
        {
            WaitForPlannedActionsEnd();
            EventRaised(new PlannedActionsEndedEvent { Turn = _turn });
            return;
        }

        if (_playersPendingPlannedActionsEndResolution.Count > 0)
            return;
        
        var actionPhaseStartedEvent = new ActionPhaseStartedEvent
        {
            Turn = _turn
        };
        
        _planningPhaseResolved = true;
        _plannedActionsEnding = false;
        EventRaised(actionPhaseStartedEvent);
    }

    private void WaitForPlannedActionsEnd()
    {
        _pendingPlayersByAbilityExecutions.Clear();
        _playersPendingPlannedActionsEndResolution = _getPlayerStableIds().ToList();
        _plannedActionsEnding = true;
    }
    
    private void StartNextAction()
    {
        if (_playersPendingActionEndResolution.Count > 0 
            || AllPlayersCompletedAbilityExecution() is false 
            || _actorInAction is null)
            return;

        var actionEndedResponseEvent = new ActionEndedResponseEvent
        {
            ActorInAction = _actorInAction.Value,
        };

        _actorInAction = null;
        EventRaised(actionEndedResponseEvent);
    }

    private bool AllPlayersCompletedAbilityExecution() => _pendingPlayersByAbilityExecutions.Values
        .All(pendingPlayers => pendingPlayers.Count == 0);

    private static IEnumerable<Guid> GetCancelledCandidates(
        IList<PlanningPhaseEndedRequestEvent> planningPhaseEndedEvents)
    {
        var checkedEventPairs = new HashSet<(Guid, Guid)>();
        
        foreach (var planningPhaseEndedA in planningPhaseEndedEvents)
        {
            foreach (var planningPhaseEndedB in planningPhaseEndedEvents)
            {
                if (planningPhaseEndedA.Id.Equals(planningPhaseEndedB.Id))
                    continue;
                
                var pair = planningPhaseEndedA.Id.CompareTo(planningPhaseEndedB.Id) < 0 
                    ? (planningPhaseEndedA.Id, planningPhaseEndedB.Id) 
                    : (planningPhaseEndedB.Id, planningPhaseEndedA.Id);
                if (checkedEventPairs.Contains(pair))
                    continue;

                foreach (var candidateEntityA in planningPhaseEndedA.CandidateEntities)
                {
                    foreach (var candidateEntityB in planningPhaseEndedB.CandidateEntities)
                    {
                        if (candidateEntityA.OccupyingPositions.Any(candidateEntityB.OccupyingPositions.Contains))
                        {
                            yield return candidateEntityA.EntityId;
                            yield return candidateEntityB.EntityId;
                        }
                    }
                }
                
                checkedEventPairs.Add(pair);
            }
        }
    }
}
