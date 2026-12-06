using Godot;
using LowAgeData.Domain.Common;

/// <summary>
/// Master node for all map-related object management: instances, visuals and pathfinding of entities, tiles and
/// fx (e.g. particles, name pending).
/// </summary>
public partial class Map : Node2D, ITurnQueries
{
	protected TurnPhase CurrentPhase { get; private set; } = null!;
	protected ActorNode? ActorInAction { get; private set; }

	TurnPhase ITurnQueries.CurrentPhase => CurrentPhase;
	ActorNode? ITurnQueries.ActorInAction => ActorInAction;
	
	public override void _Ready()
	{
		if (Log.DebugEnabled) 
			Log.Info(nameof(Map), nameof(_Ready), "Entering");
		
		EventBus.Instance.PhaseStarted += OnPhaseStarted;
		EventBus.Instance.PhaseEnded += OnPhaseEnded;
		EventBus.Instance.ActionStarted += OnActionStarted;
		EventBus.Instance.ActionEnded += OnActionEnded;
		
		base._Ready();
	}

	public override void _ExitTree()
	{
		EventBus.Instance.PhaseStarted -= OnPhaseStarted;
		EventBus.Instance.PhaseEnded -= OnPhaseEnded;
		EventBus.Instance.ActionStarted -= OnActionStarted;
		EventBus.Instance.ActionEnded -= OnActionEnded;

		
		base._ExitTree();
	}

	protected virtual void OnPhaseStarted(int turn, TurnPhase phase)
	{
		CurrentPhase = phase;
		if (CurrentPhase.Equals(TurnPhase.Planning))
			ActorInAction = null;
	}

	protected virtual void OnPhaseEnded(int turn, TurnPhase phase)
	{
		ActorInAction = null;
	}

	protected virtual void OnActionStarted(ActorNode actor)
	{
		ActorInAction = actor;
	}
	
	protected virtual void OnActionEnded(ActorNode actor)
	{
	}
}
