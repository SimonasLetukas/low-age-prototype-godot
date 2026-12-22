using Godot;

/// <summary>
/// Master node for all map-related object management: instances, visuals and pathfinding of entities, tiles and
/// fx (e.g. particles, name pending).
/// </summary>
public partial class Map : Node2D, ITurnQueries
{
	public TurnPhase CurrentPhase { get; private set; } = null!;
	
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
		
		_turnFlow.WhenPhaseStarted += OnWhenPhaseStarted;
		_turnFlow.WhenPhaseEnded += OnWhenPhaseEnded;
		_turnFlow.WhenInitiativeActionStarted += OnCoreWhenActionStarted;
		_turnFlow.WhenInitiativeActionEnded += OnCoreWhenActionEnded;
		
		base._Ready();
	}

	public override void _ExitTree()
	{
		_turnFlow.WhenPhaseStarted -= OnWhenPhaseStarted;
		_turnFlow.WhenPhaseEnded -= OnWhenPhaseEnded;
		_turnFlow.WhenInitiativeActionStarted -= OnCoreWhenActionStarted;
		_turnFlow.WhenInitiativeActionEnded -= OnCoreWhenActionEnded;

		base._ExitTree();
	}

	protected virtual void OnWhenPhaseStarted(int turn, TurnPhase phase)
	{
		CurrentPhase = phase;
	}

	protected virtual void OnWhenPhaseEnded(int turn, TurnPhase phase)
	{
	}

	protected virtual void OnActionStarted(ActorNode actor)
	{
	}
	
	protected virtual void OnActionEnded(ActorNode actor)
	{
	}

	private void OnCoreWhenActionStarted(Core.Actor actor) => OnActionStarted((ActorNode)actor.ToNode());

	private void OnCoreWhenActionEnded(Core.Actor actor) => OnActionEnded((ActorNode)actor.ToNode());
}
