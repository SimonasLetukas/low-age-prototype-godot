using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Newtonsoft.Json;

/// <summary>
/// Engine adapter for the turn flow of this peer's core <see cref="Core.Game"/>, which holds the turn and phase, the
/// initiative queue and the local player's turn requests. Rules and views subscribe to the flow's notifications
/// directly (<see cref="GameContext.TurnFlow"/>); the adapter tells the flow about destroyed actors.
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
	public IReadOnlyList<ActorNode> CurrentInitiativeQueue => _flow.CurrentInitiativeQueue.Select(ToNode).ToList();

	private TurnFlow<Core.Actor> _flow = null!;
	private Core.Game _game = null!;

	/// <summary>
	/// Called by <see cref="GameNode"/> when it creates the core game (before this node is ready).
	/// </summary>
	public void SetGame(Core.Game game)
	{
		_game = game;
		_flow = game.Turns;
	}

	public override void _Ready()
	{
		if (Log.DebugEnabled) 
			Log.Info(nameof(Turns), nameof(_Ready), "Entering");
		
		base._Ready();

		_game.Entities.EntityDestroyed += OnCoreEntityDestroyed;
	}

	public override void _ExitTree()
	{
		_game.Entities.EntityDestroyed -= OnCoreEntityDestroyed;
		
		base._ExitTree();
	}

	public void Initialize(Func<IList<ActorNode>> getActorsSortedByInitiative) => _game.SetInitiativeOrder(() => 
		getActorsSortedByInitiative().Select(actor => actor.Actor).ToList());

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
			.Select(a => new {a.InstanceId, a.Stats.Initiative?.CurrentAmount}))}'");





	
	private void OnCoreEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours) 
	    => OnEntityDestroyed(entity.ToNode(), source?.ToNode(), triggersOnDeathBehaviours);

	private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
	{
		if (entity is ActorNode actor)
			_flow.OnActorDestroyed(actor.Actor);
	}

	private static ActorNode ToNode(Core.Actor actor) => (ActorNode)actor.ToNode();
}
