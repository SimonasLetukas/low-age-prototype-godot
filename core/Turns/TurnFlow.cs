using LowAgeCommon.Extensions;

namespace LowAgeCore;

/// <summary>
/// <para>
/// The turn flow as one peer sees it: the current turn and phase, the action phase's initiative queue, and the local
/// player's requests to end the planning phase or the current action. It is driven by the turn game events; the
/// server decides when phases and actions end (<see cref="TurnCoordinator"/>).
/// </para>
/// <para>
/// An action is either played (an actor of the initiative queue, one at a time) or planned (an actor whose planned
/// ability takes its action: it starts right before that ability is executed, after the planning phase ended, and
/// ends with the others when the server ends the planned actions, before the action phase starts). The action
/// notifications (<see cref="WhenActionStarted"/>, …) are raised for both, for the rules; the played ones
/// (<see cref="WhenInitiativeActionStarted"/>, <see cref="WhenInitiativeActionEnded"/>) only for the queue's actions, for
/// what follows the actions somebody plays (the camera, the turn panel, the AI).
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

    /// <summary>
    /// An action of the queue is over on every peer, the abilities it executed as it ended included, before the next
    /// action or phase starts.
    /// </summary>
    public event Action WhenActionResolved = delegate { };
    public event Action<TActor> WhenInitiativeActionStarted = delegate { };
    public event Action<TActor> AfterInitiativeActionStarted = delegate { };
    public event Action<TActor> WhenInitiativeActionEnded = delegate { };
    public event Action<TActor> AfterInitiativeActionEnded = delegate { };
    public event Action<IList<TActor>> InitiativeQueueUpdated = delegate { };

    public int CurrentTurn { get; private set; }
    public TurnPhase CurrentPhase { get; private set; } = TurnPhase.Planning;

    /// <summary>The actor whose action it is (none outside of actions).</summary>
    public TActor? ActorInAction { get; private set; }
    public IReadOnlyList<TActor> CurrentInitiativeQueue => _initiativeQueue.ToList();

    private IList<TActor> _initiativeQueue = [];
    private readonly List<TActor> _plannedActions = [];
    private bool _planningPhaseEnded;
    private bool _waitingForServerResponse;

    /// <summary>Whether this peer asked to end the current planning phase, or the current action in the action phase.</summary>
    public bool IsEndRequested => CurrentPhase.Equals(TurnPhase.Action) ? _actionEndRequested : _waitingForServerResponse;
    private bool _actionEndRequested;

    /// <summary>
    /// Whether what this peer's player orders now still belongs to the current phase or action: not once this peer
    /// asked to end it (decided: ending the turn ends all orders, also while the other players still plan) or its end
    /// was applied (the action phase starts only after every peer executed what was planned).
    /// </summary>
    public bool TakesOrders => IsEndRequested is false
                               && (CurrentPhase.Equals(TurnPhase.Action) || _planningPhaseEnded is false);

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
        _planningPhaseEnded = true;
        WhenPhaseEnded(CurrentTurn, CurrentPhase);
        AfterPhaseEnded(CurrentTurn, CurrentPhase);
        
        PlanningPhaseEndResolved(new PlanningPhaseEndResolvedEvent
        {
            PlayerStableId = _getLocalPlayerStableId()
        });
    }

    /// <summary>
    /// The actor's planned ability (one that takes its action) is about to be executed: its action of the turn starts,
    /// unless it already did (only between the end of the planning phase and the start of the action phase).
    /// </summary>
    public void StartPlannedAction(TActor actor)
    {
        if (_planningPhaseEnded is false || _plannedActions.Contains(actor))
            return;

        _plannedActions.Add(actor);
        WhenActionStarted(actor);
        AfterActionStarted(actor);
    }

    /// <summary>
    /// The server ends the planned actions: they end in the order they started, then this peer resolves it.
    /// </summary>
    public void HandleEvent(PlannedActionsEndedEvent @event)
    {
        EndPlannedActions();

        ActionEndResolved(new ActionEndResolvedEvent
        {
            PlayerStableId = _getLocalPlayerStableId()
        });
    }

    /// <summary>
    /// The action phase starts; planned actions still going (a save from before the server ended them) end first.
    /// </summary>
    public void HandleEvent(ActionPhaseStartedEvent @event)
    {
        EndPlannedActions();
        _planningPhaseEnded = false;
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
        _actionEndRequested = true;
        WhenActionEnded(actor);
        WhenInitiativeActionEnded(actor);
        AfterActionEnded(actor);
        AfterInitiativeActionEnded(actor);
        
        _initiativeQueue.RemoveAt(0);
        InitiativeQueueUpdated(_initiativeQueue);

        ActionEndResolved(new ActionEndResolvedEvent
        {
            PlayerStableId = _getLocalPlayerStableId()
        });
    }

    public void HandleEvent(ActionEndedResponseEvent @event)
    {
        WhenActionResolved();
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
        _plannedActions.Remove(actor);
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
        WhenInitiativeActionStarted(ActorInAction);
        AfterActionStarted(ActorInAction);
        AfterInitiativeActionStarted(ActorInAction);
    }

    private void EndPlannedActions()
    {
        foreach (var actor in _plannedActions.ToList())
        {
            WhenActionEnded(actor);
            AfterActionEnded(actor);
        }

        _plannedActions.Clear();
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
