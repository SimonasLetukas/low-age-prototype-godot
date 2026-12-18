using LowAgeCommon.Extensions;

namespace LowAgeCore;

/// <summary>
/// <para>
/// The turn flow as one peer sees it: the current turn and phase, the action phase's initiative queue, and the local
/// player's requests to end the planning phase or the current action. It is driven by the turn game events; the
/// server decides when phases and actions end (<see cref="TurnCoordinator"/>).
/// </para>
/// <para>
/// All events are raised synchronously. A caller may defer <see cref="WhenPhaseStarted"/> and <see cref="WhenActionStarted"/>
/// (e.g. to the end of a frame); it must then not apply further game events until they ran, otherwise the outcome
/// depends on timing.
/// </para>
/// </summary>
public sealed class TurnFlow<TActor> where TActor : class, ITurnActor
{
    // Game events to send to the server (the local player's requests and acknowledgements)
    public event Action<PlanningPhaseEndedRequestEvent> PlanningPhaseEndRequested = delegate { };
    public event Action<PlanningPhaseEndResolvedEvent> PlanningPhaseEndResolved = delegate { };
    public event Action<ActionEndedRequestEvent> ActionEndRequested = delegate { };
    public event Action<ActionEndResolvedEvent> ActionEndResolved = delegate { };

    // Turn flow notifications
    public event Action<int, TurnPhase> WhenPhaseStarted = delegate { };
    public event Action<int, TurnPhase> AfterPhaseStarted = delegate { };
    public event Action<int, TurnPhase> WhenPhaseEnded = delegate { };
    public event Action<int, TurnPhase> AfterPhaseEnded = delegate { };
    public event Action<TActor> WhenActionStarted = delegate { };
    public event Action<TActor> AfterActionStarted = delegate { };
    public event Action<TActor> WhenActionEnded = delegate { };
    public event Action<TActor> AfterActionEnded = delegate { };
    public event Action<IList<TActor>> InitiativeQueueUpdated = delegate { };

    public int CurrentTurn { get; private set; }
    public TurnPhase CurrentPhase { get; private set; } = TurnPhase.Planning;

    /// <summary>The actor whose action it is (none outside of actions).</summary>
    public TActor? ActorInAction { get; private set; }
    public IReadOnlyList<TActor> CurrentInitiativeQueue => _initiativeQueue.ToList();

    private IList<TActor> _initiativeQueue = [];
    private bool _waitingForServerResponse;
    private bool _actionEndRequested;

    private readonly Func<IList<TActor>> _getActorsSortedByInitiative;
    private readonly Func<IList<CandidateEntity>> _getCandidateEntities;
    private readonly Func<int> _getLocalPlayerStableId;

    /// <param name="getActorsSortedByInitiative">The initiative queue for a new action phase.</param>
    /// <param name="getCandidateEntities">The local player's entities planned for placement this turn.</param>
    /// <param name="getLocalPlayerStableId">The player of this peer.</param>
    public TurnFlow(Func<IList<TActor>> getActorsSortedByInitiative, 
        Func<IList<CandidateEntity>> getCandidateEntities, Func<int> getLocalPlayerStableId)
    {
        _getActorsSortedByInitiative = getActorsSortedByInitiative;
        _getCandidateEntities = getCandidateEntities;
        _getLocalPlayerStableId = getLocalPlayerStableId;
    }

    /// <summary>
    /// The local player wants to end the planning phase (ignored while waiting for the server to end it) or the
    /// action of the actor in action (once per action: every peer ends the queue's first actor for each request, so a
    /// second one would end the next actor's action).
    /// </summary>
    public void RequestEnd()
    {
        if (_waitingForServerResponse)
            return;
        
        if (CurrentPhase.Equals(TurnPhase.Planning))
        {
            var planningPhaseEndedRequest = new PlanningPhaseEndedRequestEvent
            {
                Turn = CurrentTurn,
                PlayerStableId = _getLocalPlayerStableId(),
                CandidateEntities = _getCandidateEntities()
            };

            _waitingForServerResponse = true;
            PlanningPhaseEndRequested(planningPhaseEndedRequest);
            return;
        }

        if (CurrentPhase.Equals(TurnPhase.Action))
        {
            var actorInAction = _initiativeQueue.FirstOrDefault();
            if (actorInAction is null || _actionEndRequested)
                return;

            _actionEndRequested = true;
            ActionEndRequested(new ActionEndedRequestEvent
            {
                ActorInAction = actorInAction.InstanceId,
            });
        }
    }

    public void HandleEvent(PlanningPhaseEndedResponseEvent @event)
    {
        ActorInAction = null;
        WhenPhaseEnded(CurrentTurn, CurrentPhase);
        AfterPhaseEnded(CurrentTurn, CurrentPhase);
        
        PlanningPhaseEndResolved(new PlanningPhaseEndResolvedEvent
        {
            PlayerStableId = _getLocalPlayerStableId()
        });
    }

    public void HandleEvent(ActionPhaseStartedEvent @event)
    {
        _waitingForServerResponse = false;
        CurrentTurn = @event.Turn;
        
        AdvanceToNextPhase(false);
        
        _initiativeQueue = _getActorsSortedByInitiative();
        
        if (CurrentTurn == 0) // Turn 0 is used for initialization only
        {
            _initiativeQueue = []; // rolled (as every action phase does), but nobody acts in turn 0
            InitiativeQueueUpdated([]);
            AdvanceToNextPhase();
            return;
        }
        
        InitiativeQueueUpdated(_initiativeQueue);
        
        if (_initiativeQueue.IsEmpty())
        {
            AdvanceToNextPhase();
            return;
        }
        
        AdvanceToNextAction();
    }

    public void HandleEvent(ActionEndedRequestEvent @event)
    {
        var actor = _initiativeQueue.First();
        WhenActionEnded(actor);
        AfterActionEnded(actor);
        
        _initiativeQueue.RemoveAt(0);
        InitiativeQueueUpdated(_initiativeQueue);

        ActionEndResolved(new ActionEndResolvedEvent
        {
            PlayerStableId = _getLocalPlayerStableId()
        });
    }

    public void HandleEvent(ActionEndedResponseEvent @event)
    {
        if (_initiativeQueue.IsEmpty())
        {
            InitiativeQueueUpdated([]);
            AdvanceToNextPhase();
            return;
        }
        
        AdvanceToNextAction();
    }

    /// <summary>
    /// The actor in action ends its action (requested by the actor's owner only); any other actor leaves the
    /// initiative queue, also the next one while the previous action is ending (its end was applied and its executions
    /// run, so the next actor is at the queue's front, but its action hasn't started).
    /// </summary>
    public void OnActorDestroyed(TActor actor)
    {
        if (_initiativeQueue.IsEmpty()) 
            return;

        var currentActorInActionWasDestroyed = actor.Equals(ActorInAction) && _initiativeQueue.First().Equals(actor);
        if (currentActorInActionWasDestroyed)
        {
            if (actor.Player.StableId != _getLocalPlayerStableId() || _actionEndRequested)
                return;

            _actionEndRequested = true;
            ActionEndRequested(new ActionEndedRequestEvent
            {
                ActorInAction = actor.InstanceId,
            });
            return;
        }
        
        var removed = _initiativeQueue.Remove(actor);
        if (removed)
            InitiativeQueueUpdated(_initiativeQueue);
    }

    private void AdvanceToNextAction()
    {
        ActorInAction = _initiativeQueue.First();
        _actionEndRequested = false;
        WhenActionStarted(ActorInAction);
        AfterActionStarted(ActorInAction);
    }

    private void AdvanceToNextPhase(bool raiseEndTurnEvent = true)
    {
        if (raiseEndTurnEvent)
        {
            ActorInAction = null;
            WhenPhaseEnded(CurrentTurn, CurrentPhase);
            AfterPhaseEnded(CurrentTurn, CurrentPhase);
        }

        CurrentPhase = CurrentPhase.Next();

        if (CurrentPhase.Equals(TurnPhase.Planning))
        {
            CurrentTurn++;
            ActorInAction = null;
        }

        WhenPhaseStarted(CurrentTurn, CurrentPhase);
        AfterPhaseStarted(CurrentTurn, CurrentPhase);
    }
}
