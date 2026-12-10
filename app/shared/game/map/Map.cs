using Godot;

/// <summary>
/// Master node for all map-related object management: instances, visuals and pathfinding of entities, tiles and
/// fx (e.g. particles, name pending).
/// </summary>
public partial class Map : Node2D, ITurnQueries
{
	public TurnPhase CurrentPhase { get; private set; } = null!;
	public ActorNode? ActorInAction { get; private set; }
	
	protected Core.Game Game { get; private set; } = null!;
	private TurnFlow<Core.Actor> _turnFlow = null!;

	/// <summary>
	/// Called by <see cref="GameNode"/> when it creates the core game (before this node is ready).
	/// </summary>
	public void SetGame(Core.Game game)
	{
		Game = game;
		_turnFlow = game.Turns;
	}

	public override void _Ready()
	{
		if (Log.DebugEnabled) 
			Log.Info(nameof(Map), nameof(_Ready), "Entering");
		
		_turnFlow.PhaseStarted += OnPhaseStarted;
		_turnFlow.PhaseEnded += OnPhaseEnded;
		_turnFlow.ActionStarted += OnCoreActionStarted;
		_turnFlow.ActionEnded += OnCoreActionEnded;
		
		base._Ready();
	}

	public override void _ExitTree()
	{
		_turnFlow.PhaseStarted -= OnPhaseStarted;
		_turnFlow.PhaseEnded -= OnPhaseEnded;
		_turnFlow.ActionStarted -= OnCoreActionStarted;
		_turnFlow.ActionEnded -= OnCoreActionEnded;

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

	private void OnCoreActionStarted(Core.Actor actor) => OnActionStarted((ActorNode)actor.ToNode());

	private void OnCoreActionEnded(Core.Actor actor) => OnActionEnded((ActorNode)actor.ToNode());
}
