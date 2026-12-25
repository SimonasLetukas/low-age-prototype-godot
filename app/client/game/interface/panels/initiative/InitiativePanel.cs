using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;

/// <summary>
/// The actors of the phase: in the action phase the initiative queue, its first actor outlined as the one in action; in
/// the planning phase the local player's actors that could start a planning ability
/// (<see cref="Core.LocalPlayer.ActorsWithPlanningAbilities"/>), none of them outlined. Clicking an actor selects it,
/// double-clicking it also moves the camera to it.
/// </summary>
public partial class InitiativePanel : Control
{
	public event Action<ActorNode?> ActorHovered = delegate { };
	public event Action<ActorNode?> ActorSelected = delegate { };
	public event Action<ActorNode> ActorDoubleClicked = delegate { };
	
	private const float PanelMoveDuration = 0.05f;
	
	// Planning abilities become available or not through rules that raise no single notification (an activation in
	// the planning phase stays on this peer), so in the planning phase the panel looks at them a few times a second
	private const double PlanningRefreshSeconds = 0.25;
	
	private NinePatchRect _background = null!;
	private HBoxContainer _container = null!;
	private Control _outline = null!;
	private double _sincePlanningRefresh = PlanningRefreshSeconds;

	private bool _hidden = false;
	private IList<ActorNode> _currentInitiativeQueue = [];
	private ActorNode? _currentlySelectedActor;
	private InitiativeButton? _currentlyHoveringButton;
	private readonly Dictionary<ActorNode, InitiativeButton> _buttonsByActor = new();
	
	private TurnFlow<Core.Actor> _turnFlow = null!;

	public override void _Ready()
	{
		base._Ready();
		
		_background = GetNode<NinePatchRect>("Background");
		_container = GetNode<HBoxContainer>($"{nameof(ScrollContainer)}/{nameof(MarginContainer)}/{nameof(HBoxContainer)}");
		_outline = GetNode<Control>($"{nameof(ScrollContainer)}/{nameof(MarginContainer)}/Outline");
		
		Reset();
		HidePanel();

		_turnFlow = this.GetGameContext().TurnFlow;

		_turnFlow.InitiativeQueueUpdated += OnCoreInitiativeQueueUpdated;
		ClientState.Instance.NewTileFocused += OnNewTileFocused;
		ClientState.Instance.EntityRevealedUpdated += OnEntityRevealedUpdated;
	}

	public override void _ExitTree()
	{
		_turnFlow.InitiativeQueueUpdated -= OnCoreInitiativeQueueUpdated;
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
		var actors = (this.GetGameContext().Game.LocalPlayer?.ActorsWithPlanningAbilities() ?? [])
			.Select(actor => (ActorNode)actor.ToNode())
			.ToList();
		if (actors.SequenceEqual(_currentInitiativeQueue) is false || _outline.Visible)
			OnInitiativeQueueUpdated(actors, false);
	}

	public void OnEntitySelected(EntityNode entity)
	{
		var button = GetButtonByEntity(entity);

		if (button is null)
			return;

		button.SetSelected(true);
		_currentlySelectedActor = (ActorNode)entity;
	}

	public void OnEntityDeselected(EntityNode entity)
	{
		var button = GetButtonByEntity(entity);

		if (button is null)
			return;
		
		button.SetSelected(false);
		_currentlySelectedActor = null;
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
		
		if (_currentInitiativeQueue.IsEmpty())
		{
			if (_hidden is false)
				HidePanel();
			return;
		}
		
		Reset();
		Populate();
		
		if (_currentlySelectedActor is not null 
		    && _buttonsByActor.TryGetValue(_currentlySelectedActor, out var selectedButton))
			selectedButton.SetSelected(true);

		if (_hidden)
		{
			ShowPanel();
		}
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

		if (_currentlyHoveringButton != null 
		    && _currentlyHoveringButton.Actor.Equals(_currentlySelectedActor))
		{
			_currentlyHoveringButton = null;
			ActorHovered(null);
		}
		
		ActorSelected(_currentlySelectedActor);
	}

	private void OnInitiativeButtonHovering(bool flag, ActorNode actor) => ActorHovered(flag ? actor : null);

	private void OnInitiativeButtonDoubleClicked(ActorNode actor) => ActorDoubleClicked(actor);

	private void HidePanel()
	{
		_currentlySelectedActor = null;
		_hidden = true;
		
		var tween = CreateTween();
		tween.TweenProperty(this, "offset_top", -_background.Size.Y * 4, PanelMoveDuration)
			.FromCurrent()
			.SetTrans(Tween.TransitionType.Quad);

		var tweenHide = CreateTween();
		tweenHide.TweenProperty(this, "visible", false, PanelMoveDuration)
			.FromCurrent()
			.SetDelay(PanelMoveDuration);
	}

	private void ShowPanel()
	{
		Visible = true;
		_hidden = false;
		
		var tween = CreateTween();
		tween.TweenProperty(this, "offset_top", 0, PanelMoveDuration)
			.FromCurrent()
			.SetTrans(Tween.TransitionType.Quad);
	}

	private void Reset()
	{
		_buttonsByActor.Clear();
		_currentlyHoveringButton = null;
		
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

	private void OnCoreInitiativeQueueUpdated(IList<Core.Actor> actors)
	{
		if (_turnFlow.CurrentPhase.Equals(TurnPhase.Action))
			OnInitiativeQueueUpdated(actors.Select(actor => (ActorNode)actor.ToNode()).ToList(), true);
	}
}
