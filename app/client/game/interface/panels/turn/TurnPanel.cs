using System;
using Godot;

public partial class TurnPanel : Control
{
	public event Action NextTurnClicked = delegate { };

	private TurnPhase _currentPhase = TurnPhase.Planning;
	
	private RichTextLabel _turnCounterHundred = null!;
	private RichTextLabel _turnCounterTen = null!;
	private RichTextLabel _turnCounterSingle = null!;
	private RichTextLabel _phaseLabel = null!;
	private RichTextLabel _nextTurnText = null!;
	private BaseButton _nextTurnButton = null!;
	
	private TurnFlow<Core.Actor> _turnFlow = null!;
	private Core.LocalPlayer _localPlayer = null!;

	public override void _Ready()
	{
		base._Ready();
		
		_turnCounterHundred = GetNode<RichTextLabel>("TurnCounter/HundredDigits");
		_turnCounterTen = GetNode<RichTextLabel>("TurnCounter/TenDigits");
		_turnCounterSingle = GetNode<RichTextLabel>("TurnCounter/SingleDigits");
		_phaseLabel = GetNode<RichTextLabel>("PhaseLabel");
		_nextTurnText = GetNode<RichTextLabel>("NextTurnText");
		_nextTurnButton = GetNode<BaseButton>("NextTurnButton");
		
		_nextTurnButton.Clicked += OnNextTurnButtonClicked;
		_turnFlow = this.GetGameContext().TurnFlow;
		_localPlayer = this.GetGameContext().Game.LocalPlayer!;
		_turnFlow.WhenPhaseStarted += OnWhenPhaseStarted;
		_turnFlow.WhenInitiativeActionStarted += OnCoreWhenActionStarted;
	}

	private void OnActionStarted(ActorNode actor) => SetTurnButtonDisable(_localPlayer.HoldsTheTurn().IsValid is false);

	public override void _ExitTree()
	{
		_nextTurnButton.Clicked -= OnNextTurnButtonClicked;
		_turnFlow.WhenPhaseStarted -= OnWhenPhaseStarted;
		_turnFlow.WhenInitiativeActionStarted -= OnCoreWhenActionStarted;
		
		base._ExitTree();
	}

	public void SetGameEnd(bool playerDefeated)
	{
		_nextTurnButton.SetDisabled(true);
		_nextTurnText.Text = playerDefeated ? "[center][b]Defeated!" : "[center][b]Winner!";
	}

	public void OnWhenPhaseStarted(int turn, TurnPhase phase)
	{
		_currentPhase = phase;
		SetTurnButtonDisable(_localPlayer.HoldsTheTurn().IsValid is false); // in the action phase, until an action starts
		
		SetTurnCounter(turn);
		SetPhaseLabel(phase);
	}

	private void SetTurnCounter(int turn)
	{
		var lastThreeDigits = turn % 1000;
		
		var hundreds = (lastThreeDigits / 100) % 10;
		var tens = (lastThreeDigits / 10) % 10;
		var ones = lastThreeDigits % 10;

		_turnCounterHundred.Text = $"[center]{hundreds.ToString()}";
		_turnCounterTen.Text = $"[center]{tens.ToString()}";
		_turnCounterSingle.Text = $"[center]{ones.ToString()}";
	}

	private void SetPhaseLabel(TurnPhase phase) => _phaseLabel.Text = $"{phase.ToDisplayValue().Capitalize()} Phase";

	private void SetTurnButtonDisable(bool to)
	{
		_nextTurnButton.SetDisabled(to);
		_nextTurnText.Text = to ? "[center][b]Waiting..." : "[center][b]Next Turn";
	}
	
	/// <summary>As a click on the "Next Turn" button: nothing while it can't be clicked.</summary>
	public void PressNextTurn()
	{
		if (_nextTurnButton.IsDisabled is false)
			OnNextTurnButtonClicked();
	}

	private void OnNextTurnButtonClicked()
	{
		if (_currentPhase.Equals(TurnPhase.Planning))
			SetTurnButtonDisable(true);
		
		NextTurnClicked();
	}

	private void OnCoreWhenActionStarted(Core.Actor actor) => OnActionStarted((ActorNode)actor.ToNode());
}
