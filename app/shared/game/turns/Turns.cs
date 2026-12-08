using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeData.Domain.Common;
using Newtonsoft.Json;

/// <summary>
/// Engine adapter for this peer's <see cref="TurnFlow{TActor}"/> (core), which holds the turn and phase, the
/// initiative queue and the local player's turn requests. The adapter publishes the flow's notifications on
/// <see cref="EventBus"/> — <see cref="EventBus.PhaseStarted"/> and <see cref="EventBus.ActionStarted"/> at the end of
/// the frame — and tells the flow about destroyed actors.
/// </summary>
public partial class Turns : Node2D
{
	public event Action<PlanningPhaseEndedRequestEvent> PlanningPhaseEnded
	{
		add => _flow.PlanningPhaseEndRequested += value;
		remove => _flow.PlanningPhaseEndRequested -= value;
	}

	public event Action<PlanningPhaseEndResolvedEvent> PlanningPhaseEndResolved
	{
		add => _flow.PlanningPhaseEndResolved += value;
		remove => _flow.PlanningPhaseEndResolved -= value;
	}

	public event Action<ActionEndedRequestEvent> ActionEnded
	{
		add => _flow.ActionEndRequested += value;
		remove => _flow.ActionEndRequested -= value;
	}

	public event Action<ActionEndResolvedEvent> ActionEndResolved
	{
		add => _flow.ActionEndResolved += value;
		remove => _flow.ActionEndResolved -= value;
	}

	public int CurrentTurn => _flow.CurrentTurn;
	public TurnPhase CurrentPhase => _flow.CurrentPhase;
	public IReadOnlyList<ActorNode> CurrentInitiativeQueue => _flow.CurrentInitiativeQueue;

	/// <summary>
	/// True while a deferred <see cref="EventBus.PhaseStarted"/> / <see cref="EventBus.ActionStarted"/> is waiting for
	/// the end of the frame. Replaying a saved game must not execute further events until these ran, otherwise the
	/// outcome depends on how many events fit into a frame.
	/// </summary>
	public bool HasPendingDeferredEvents => _pendingDeferredEvents > 0;

	private int _pendingDeferredEvents;

	private readonly TurnFlow<ActorNode> _flow;
	private Func<IList<ActorNode>>? _getActorsSortedByInitiative;
	private Func<IList<EntityNode>>? _getCandidateEntities;

	public Turns()
	{
		_flow = new TurnFlow<ActorNode>(
			() => _getActorsSortedByInitiative is null ? [] : _getActorsSortedByInitiative(),
			() => _getCandidateEntities is null ? [] : _getCandidateEntities().Select(x => 
				new CandidateEntity
				{
					EntityId = x.InstanceId,
					OccupyingPositions = x.EntityOccupyingPositions.ToList(),
				}).ToList(),
			() => Players.Instance.Current.StableId);
	}

	public override void _Ready()
	{
		if (Log.DebugEnabled) 
			Log.Info(nameof(Turns), nameof(_Ready), "Entering");
		
		base._Ready();

		_flow.PhaseStarted += OnPhaseStarted;
		_flow.PhaseEnded += OnPhaseEnded;
		_flow.ActionStarted += OnActionStarted;
		_flow.ActionEnded += OnActionEnded;
		_flow.InitiativeQueueUpdated += OnInitiativeQueueUpdated;
		EventBus.Instance.EntityDestroyed += OnEntityDestroyed;
	}

	public override void _ExitTree()
	{
		_flow.PhaseStarted -= OnPhaseStarted;
		_flow.PhaseEnded -= OnPhaseEnded;
		_flow.ActionStarted -= OnActionStarted;
		_flow.ActionEnded -= OnActionEnded;
		_flow.InitiativeQueueUpdated -= OnInitiativeQueueUpdated;
		EventBus.Instance.EntityDestroyed -= OnEntityDestroyed;
		
		base._ExitTree();
	}

	public void Initialize(Func<IList<ActorNode>> getActorsSortedByInitiative, 
		Func<IList<EntityNode>> getCandidateEntities)
	{
		_getActorsSortedByInitiative = getActorsSortedByInitiative;
		_getCandidateEntities = getCandidateEntities;
	}

	public void OnNextTurnButtonClicked() => _flow.RequestEnd();

	public void HandleEvent(PlanningPhaseEndedResponseEvent @event) => _flow.HandleEvent(@event);

	public void HandleEvent(ActionPhaseStartedEvent @event) => _flow.HandleEvent(@event);

	public void HandleEvent(ActionEndedRequestEvent @event)
	{
		if (Log.DebugEnabled)
			LogInitiativeQueue($"{nameof(HandleEvent)}.{nameof(ActionEndedRequestEvent)}");
		
		_flow.HandleEvent(@event);
	}

	public void HandleEvent(ActionEndedResponseEvent @event)
	{
		if (Log.DebugEnabled)
			LogInitiativeQueue($"{nameof(HandleEvent)}.{nameof(ActionEndedResponseEvent)}");
		
		_flow.HandleEvent(@event);
	}

	private void LogInitiativeQueue(string method) => Log.Info(nameof(Turns), method, 
		$"Initiative queue '{JsonConvert.SerializeObject(_flow.CurrentInitiativeQueue
			.Select(a => new {a.InstanceId, a.Initiative?.CurrentAmount}))}'");

	private void OnPhaseStarted(int turn, TurnPhase phase)
	{
		_pendingDeferredEvents++;
		Callable.From(() =>
		{
			_pendingDeferredEvents--;
			EventBus.Instance.RaisePhaseStarted(turn, phase);
		}).CallDeferred();
	}

	private static void OnPhaseEnded(int turn, TurnPhase phase) => EventBus.Instance.RaisePhaseEnded(turn, phase);

	private void OnActionStarted(ActorNode actor)
	{
		_pendingDeferredEvents++;
		Callable.From(() =>
		{
			_pendingDeferredEvents--;
			EventBus.Instance.RaiseActionStarted(actor);
		}).CallDeferred();
	}

	private static void OnActionEnded(ActorNode actor) => EventBus.Instance.RaiseActionEnded(actor);

	private static void OnInitiativeQueueUpdated(IList<ActorNode> queue) 
		=> EventBus.Instance.RaiseInitiativeQueueUpdated(queue);
	
	private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
	{
		if (entity is ActorNode actor)
			_flow.OnActorDestroyed(actor);
	}
}
