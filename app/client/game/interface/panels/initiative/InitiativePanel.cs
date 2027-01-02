using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;

/// <summary>
/// The actors of the phase: in the action phase the initiative queue, its first actor outlined as the one in action; in
/// the planning phase the local player's actors that could start a planning ability
/// (<see cref="Core.LocalPlayer.ActorsWithPlanningAbilities"/>), none of them outlined. Always shown, empty when there
/// is nobody. Clicking an actor selects it (again: deselects it), double-clicking it selects it and moves the camera
/// to it.
/// </summary>
public partial class InitiativePanel : Control
{
	public event Action<ActorNode?> ActorHovered = delegate { };
	public event Action<ActorNode?> ActorSelected = delegate { };
	public event Action<ActorNode> ActorDoubleClicked = delegate { };
	
	// Planning abilities become available or not through rules that raise no single notification (an activation in
	// the planning phase stays on this peer), so in the planning phase the panel looks at them a few times a second
	private const double PlanningRefreshSeconds = 0.25;
	
	private HBoxContainer _container = null!;
	private Control _outline = null!;
	private double _sincePlanningRefresh = PlanningRefreshSeconds;

	private IList<ActorNode> _currentInitiativeQueue = [];
	private ActorNode? _currentlySelectedActor;
	private InitiativeButton? _currentlyHoveringButton;
	private readonly Dictionary<ActorNode, InitiativeButton> _buttonsByActor = new();
	
	private TurnFlow<Core.Actor> _turnFlow = null!;
	private Core.LocalPlayer _localPlayer = null!;

	public override void _Ready()
	{
		base._Ready();
		
		_container = GetNode<HBoxContainer>($"{nameof(ScrollContainer)}/{nameof(MarginContainer)}/{nameof(HBoxContainer)}");
		_outline = GetNode<Control>($"{nameof(ScrollContainer)}/{nameof(MarginContainer)}/Outline");
		
		Reset();

		_turnFlow = this.GetGameContext().TurnFlow;
		_localPlayer = this.GetGameContext().Game.LocalPlayer!;

		_turnFlow.InitiativeQueueUpdated += OnCoreInitiativeQueueUpdated;
		_localPlayer.SleepChanged += OnSleepChanged;
		ClientState.Instance.NewTileFocused += OnNewTileFocused;
		ClientState.Instance.EntityRevealedUpdated += OnEntityRevealedUpdated;
	}

	public override void _ExitTree()
	{
		_turnFlow.InitiativeQueueUpdated -= OnCoreInitiativeQueueUpdated;
		_localPlayer.SleepChanged -= OnSleepChanged;
		ClientState.Instance.NewTileFocused -= OnNewTileFocused;
		ClientState.Instance.EntityRevealedUpdated -= OnEntityRevealedUpdated;
		
		base._ExitTree();
	}

	public override void _Process(double delta)
	{
		base._Process(delta);

		if (_turnFlow.CurrentPhase.Equals(TurnPhase.Planning) is false)
			return;

		_sincePlanningRefresh += delta;
		if (_sincePlanningRefresh < PlanningRefreshSeconds)
			return;

		_sincePlanningRefresh = 0;
		var actors = _localPlayer.ActorsWithPlanningAbilities()
			.Select(actor => (ActorNode)actor.ToNode())
			.ToList();
		if (actors.SequenceEqual(_currentInitiativeQueue) is false || _outline.Visible)
			OnInitiativeQueueUpdated(actors, false);
	}

	public void OnEntitySelected(EntityNode entity)
	{
		_currentlySelectedActor = entity as ActorNode;
		GetButtonByEntity(entity)?.SetSelected(true);
	}

	public void OnEntityDeselected(EntityNode entity)
	{
		_currentlySelectedActor = null;
		GetButtonByEntity(entity)?.SetSelected(false);
	}

	private InitiativeButton? GetButtonByEntity(EntityNode entity)
	{
		if (_currentInitiativeQueue.IsEmpty())
			return null;

		if (entity is not ActorNode actor)
			return null;

		return _buttonsByActor.GetValueOrDefault(actor);
	}

	private void OnInitiativeQueueUpdated(IList<ActorNode> actors, bool firstActorInAction)
	{
		_currentInitiativeQueue = actors;
		_outline.Visible = firstActorInAction;
		
		Reset();
		Populate();
		
		if (_currentlySelectedActor is not null 
		    && _buttonsByActor.TryGetValue(_currentlySelectedActor, out var selectedButton))
			selectedButton.SetSelected(true);
	}

	private void Populate()
	{
		foreach (var actor in _currentInitiativeQueue)
		{
			var initiativeButton = InitiativeButton.InstantiateAsChild(actor, _container);
			initiativeButton.Clicked += OnInitiativeButtonClicked;
			initiativeButton.Hovering += OnInitiativeButtonHovering;
			initiativeButton.DoubleClicked += OnInitiativeButtonDoubleClicked;
			_buttonsByActor[actor] = initiativeButton;
		}
	}

	private void OnInitiativeButtonClicked(ActorNode actor)
	{
		_currentlySelectedActor = actor switch
		{
			_ when _currentlySelectedActor is null => actor,
			_ when _currentlySelectedActor.Equals(actor) => null,
			_ => actor,
		};

		_currentlyHoveringButton = null;
		ActorHovered(null);
		ActorSelected(_currentlySelectedActor);
	}

	private void OnInitiativeButtonHovering(bool flag, ActorNode actor) => ActorHovered(flag ? actor : null);

	/// <summary>
	/// A double click leaves the actor selected: its first click may have just deselected it.
	/// </summary>
	private void OnInitiativeButtonDoubleClicked(ActorNode actor)
	{
		if (actor.Equals(_currentlySelectedActor) is false)
		{
			_currentlySelectedActor = actor;
			ActorSelected(actor);
		}

		ActorDoubleClicked(actor);
	}

	private void Reset()
	{
		_buttonsByActor.Clear();
		_currentlyHoveringButton = null;
		ActorHovered(null); // A button freed under the mouse doesn't tell that it is left
		
		foreach (var child in _container.GetChildren())
		{
			if (child is InitiativeButton initiativeButton)
			{
				initiativeButton.Clicked -= OnInitiativeButtonClicked;
				initiativeButton.Hovering -= OnInitiativeButtonHovering;
				initiativeButton.DoubleClicked -= OnInitiativeButtonDoubleClicked;
			}
			
			child.QueueFree();
		}
	}

	private void OnNewTileFocused(Vector2Int mapPosition, Terrain terrain, IList<EntityNode>? entities)
	{
		if (_currentlyHoveringButton != null)
		{
			_currentlyHoveringButton.SetHovering(false);
			_currentlyHoveringButton = null;
		}

		if (entities is null || entities.IsEmpty() || _currentInitiativeQueue.IsEmpty())
			return;

		if (entities.FirstOrDefault(e => e.IsRevealed() && e is ActorNode { HasInitiative: true }) 
		    is not ActorNode actorWithInitiative)
			return;

		if (_buttonsByActor.TryGetValue(actorWithInitiative, out var button) is false)
			return;
		
		_currentlyHoveringButton = button;
		button.SetHovering(true);
	}
	
	private void OnEntityRevealedUpdated(EntityNode entity, bool isRevealed)
	{
		if (entity is not ActorNode actor || _buttonsByActor.TryGetValue(actor, out var button) is false)
			return;
		
		button.UpdateDisplay();
	}

	private void OnSleepChanged(Core.Actor actor) => _sincePlanningRefresh = PlanningRefreshSeconds;

	private void OnCoreInitiativeQueueUpdated(IList<Core.Actor> actors)
	{
		if (_turnFlow.CurrentPhase.Equals(TurnPhase.Action))
			OnInitiativeQueueUpdated(actors.Select(actor => (ActorNode)actor.ToNode()).ToList(), true);
	}
}
