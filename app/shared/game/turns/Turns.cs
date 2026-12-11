using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Newtonsoft.Json;

/// <summary>
/// Engine adapter for the turn flow of this peer's core <see cref="Core.Game"/>, which holds the turn and phase, the
/// initiative queue and the local player's turn requests (sent through the core game). Rules and views subscribe to
/// the flow's notifications directly (<see cref="GameContext.TurnFlow"/>); this adapter only exposes its state.
/// </summary>
public partial class Turns : Node2D
{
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

	}

	public override void _ExitTree()
	{
		
		base._ExitTree();
	}


	private static ActorNode ToNode(Core.Actor actor) => (ActorNode)actor.ToNode();
}
