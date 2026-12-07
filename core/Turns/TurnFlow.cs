using LowAgeCommon.Extensions;
using LowAgeCore.Events;
using LowAgeData.Domain.Common;

namespace LowAgeCore.Turns;

/// <summary>
/// <para>
/// The turn flow as one peer sees it: the current turn and phase, the action phase's initiative queue, and the local
/// player's requests to end the planning phase or the current action. It is driven by the turn game events; the
/// server decides when phases and actions end (<see cref="TurnCoordinator"/>).
/// </para>
/// <para>
/// All events are raised synchronously. An engine may defer <see cref="PhaseStarted"/> and <see cref="ActionStarted"/>
/// (the Godot adapter raises them at the end of the frame); it must then not apply further game events until they
/// ran, otherwise the outcome depends on frame timing.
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
    public event Action<int, TurnPhase> PhaseStarted = delegate { };
    public event Action<int, TurnPhase> PhaseEnded = delegate { };
    public event Action<TActor> ActionStarted = delegate { };
    public event Action<TActor> ActionEnded = delegate { };
    public event Action<IList<TActor>> InitiativeQueueUpdated = delegate { };

    public int CurrentTurn { get; private set; }
    public TurnPhase CurrentPhase { get; private set; } = TurnPhase.Planning;
    public IReadOnlyList<TActor> CurrentInitiativeQueue => _initiativeQueue.ToList();

    private IList<TActor> _initiativeQueue = [];
    private bool _waitingForServerResponse;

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
    /// action of the actor in action.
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
            if (actorInAction is null) 
                return;
            
            ActionEndRequested(new ActionEndedRequestEvent
            {
                ActorInAction = actorInAction.InstanceId,
            });
        }
    }

    public void HandleEvent(PlanningPhaseEndedResponseEvent @event)
    {
        PhaseEnded(CurrentTurn, CurrentPhase);
        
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
        ActionEnded(_initiativeQueue.First());
        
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
    /// initiative queue.
    /// </summary>
    public void OnActorDestroyed(TActor actor)
    {
        if (_initiativeQueue.IsEmpty()) 
            return;

        var currentActorInActionWasDestroyed = _initiativeQueue.First().Equals(actor);
        if (currentActorInActionWasDestroyed)
        {
            if (actor.Player.StableId != _getLocalPlayerStableId())
                return; 
            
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

    private void AdvanceToNextAction() => ActionStarted(_initiativeQueue.First());

    private void AdvanceToNextPhase(bool raiseEndTurnEvent = true)
    {
        if (raiseEndTurnEvent)
            PhaseEnded(CurrentTurn, CurrentPhase);

        CurrentPhase = CurrentPhase.Next();

        if (CurrentPhase.Equals(TurnPhase.Planning))
            CurrentTurn++;

        PhaseStarted(CurrentTurn, CurrentPhase);
    }
}
