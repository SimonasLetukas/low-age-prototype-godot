using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using Area = LowAgeCommon.Area;

public partial class ClientMap : Map, IMapQueries, IMapView
{
	[Export] public bool DebugLinesEnabled { get; set; } = false;

	public event Action FinishedInitializing = delegate { };
	public event Action<EntityNode> EntityIsBeingPlaced = delegate { };

	public Entities Entities { get; private set; } = null!;
	private IPathfinding Pathfinding => _gameMap.Pathfinding;
	private GameMap _gameMap = null!;

	private Vector2Int _mapSize = Vector2Int.Max;
	private Tiles _tileMap = null!;
	private FocusedTile _focusedTile = null!;
	private MapPreviews _previews = null!;
	private CreationPreview _creationPreview = null!;
	private ActorNode? _hoveredInitiativePanelActor;
	private SelectionOverlay _selectionOverlay = SelectionOverlay.None;

	private enum SelectionOverlay
	{
		None,
		Movement,
		Attack,
		Target,
		Placement,
	}

	/// <summary>Where the selected unit can move to, as the movement overlay shows it.</summary>
	private IList<Point> _moveTargets = [];

	private IAbilityNode? _selectedAbility;

	/// <summary>The entity the selected ability's first aim selected: its second aim selects a tile around it.</summary>
	private EntityNode? _firstAim;
	private (BuildNode?, EntityId?) _previousBuildSelection = (null, null);
	private Node2D _lines = null!;
	private MapArrows _arrows = null!;

	private bool _tileMapIsInitialized = false;

	private bool _paused = true;
	
	public override void _Ready()
	{
		base._Ready();
		ProcessMode = ProcessModeEnum.Always;
		
		_tileMap = GetNode<Tiles>($"{nameof(Tiles)}");
		Entities = GetNode<Entities>($"{nameof(Entities)}");
		_lines = GetNode<Node2D>($"Lines");
		var reservationArrows = new Node2D { Name = "ReservationArrows" };
		AddChild(reservationArrows);
		var createdArrows = new Node2D { Name = "CreatedArrows" };
		AddChild(createdArrows);
		_arrows = new MapArrows(Game, _tileMap, this, GetNode<Node2D>("Arrows"), reservationArrows, createdArrows);
		
		ResetLines();
		_arrows.Clear();

		Entities.MovementFinished += OnEntitiesMovementFinished;
		Entities.NewPositionOccupied += OnEntitiesNewPositionOccupied;
		_tileMap.FinishedInitialInitializing += OnTileMapFinishedInitialInitializing;
		Game.Entities.EntityDestroyed += OnCoreEntityDestroyed;
		Game.Entities.EntityReplaced += OnCoreEntityReplaced;
		Game.Turns.PlanningPhaseEndRequested += OnPlanningPhaseEndRequested;
		ClientState.Instance.NewTileFocused += OnNewTileFocused;
	}

	public override void _ExitTree()
	{
		Entities.MovementFinished -= OnEntitiesMovementFinished;
		Entities.NewPositionOccupied -= OnEntitiesNewPositionOccupied;
		_tileMap.FinishedInitialInitializing -= OnTileMapFinishedInitialInitializing;
		Game.Entities.EntityDestroyed -= OnCoreEntityDestroyed;
		Game.Entities.EntityReplaced -= OnCoreEntityReplaced;
		Game.Turns.PlanningPhaseEndRequested -= OnPlanningPhaseEndRequested;
		ClientState.Instance.NewTileFocused -= OnNewTileFocused;
		
		base._ExitTree();
	}

	#region Initialization

	public void Initialize(MapCreatedEvent @event, GameContext context)
	{
		Entities.SetContext(context);
		if (Log.DebugEnabled)
			Log.Info(nameof(ClientMap), nameof(Initialize), 
				$"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
		_mapSize = @event.MapSize;

		Position = new Vector2(((float)Mathf.Max(_mapSize.X, _mapSize.Y) * Constants.TileWidth) / 2, Position.Y);
		_gameMap = Game.Map!;
		_tileMap.Initialize(_gameMap, @event.Tiles);

		_focusedTile = _tileMap.Elevatable.Focused;
		_previews = new MapPreviews(Game, _tileMap);
		_creationPreview = new CreationPreview(Game, _tileMap, this);

		_lines.Visible = Log.DebugEnabled && DebugLinesEnabled;
		
	}

	#region IMapQueries

	public Vector2 GetGlobalPositionFromMapPosition(Vector2Int mapPosition) 
		=> _tileMap.GetGlobalPositionFromMapPosition(mapPosition);
	public IList<Tiles.TileInstance?> GetTiles(IList<Vector2Int> at, bool isHighGround) 
		=> _tileMap.GetTiles(at, isHighGround);
	public IList<Tiles.TileInstance?> GetHighestTiles(IList<Vector2Int> at) => _tileMap.GetHighestTiles(at);
	public Tiles.TileInstance? GetTile(Vector2Int at, bool isHighGround) => _tileMap.GetTile(at, isHighGround);
	public Tiles.TileInstance? GetTile(Point point) => _tileMap.GetTile(point);
	public ICollection<Tiles.TileInstance> RevealedTilesByAllPlayers => _tileMap.RevealedTilesByAllPlayers;
	public TileGrid Grid => _gameMap.Grid;
	public GameMap GameMap => _gameMap;

	#endregion IMapQueries

	private void OnTileMapFinishedInitialInitializing()
	{
		if (Log.DebugEnabled)
			Log.Info(nameof(ClientMap), nameof(OnTileMapFinishedInitialInitializing),
				$"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
		_tileMapIsInitialized = true;
		FinishInitialization();
	}

	private void FinishInitialization()
	{
		if (_tileMapIsInitialized is false)
			return;
		
		FinishedInitializing();
	}

	#endregion Initialization
	
	public override void _Process(double delta)
	{
		base._Process(delta);

		// ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
		if (_gameMap?.IsInitialized is not true)
			return;

		_previews.Update(Entities.SelectedEntity?.Entity, _selectedAbility?.Ability);
		_previews.UpdateMasks((Entities.EntityInPlacement ?? Entities.SelectedEntity)?.Entity);
		if (_paused)
			return;
		
		var mousePosition = GetGlobalMousePosition();

		if (_selectionOverlay is SelectionOverlay.None)
		{
			UpdateHoveredEntity(mousePosition);
		}

		if (_selectionOverlay is SelectionOverlay.Movement)
		{
			UpdateHoveredEntity(mousePosition);

			if (Entities.SelectedEntity is not UnitNode selectedUnit || selectedUnit.ActionEconomy.CanMove is false)
				return;

			// TODO optimization: only if focused tile changed from above, display path
			if (_focusedTile.IsWithinTheMap || _hoveredInitiativePanelActor != null)
			{
				var hovered = _hoveredInitiativePanelActor?.EntityPrimaryTile.Point
				              ?? _focusedTile.CurrentTile!.Point;
				var to = Game.Movement.TargetCovering(selectedUnit.Unit, hovered, _moveTargets) ?? hovered;
				var size = Entities.SelectedEntity!.EntitySize.X;
				var path = Game.Movement.FindPath(selectedUnit.Unit, to);
				_tileMap.Elevatable.SetPathTiles(path, size);
			}
		}

		if (_selectionOverlay is SelectionOverlay.Attack)
			UpdateTargetedEntity(UpdateHoveredEntity(mousePosition), Entities.SelectedEntity);

		if (_selectionOverlay is SelectionOverlay.Target)
		{
			UpdateAimedDamage(UpdateHoveredEntity(mousePosition));
			UpdateSecondAim();
		}

		if (_selectionOverlay is SelectionOverlay.Placement)
		{
			var mapPosition = _tileMap.GetMapPositionFromGlobalPosition(mousePosition);
			var globalPosition = _tileMap.GetGlobalPositionFromMapPosition(mapPosition);
			Entities.UpdateEntityInPlacement(mapPosition, globalPosition);
		}

		HandleFlattenInput();
		HandleMovementAttackToggle();
	}

	public void SetPaused(bool to)
	{
		_paused = to;
		// ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
		_focusedTile?.SetPaused(to);
		Entities.SetPaused(to);
	}
	
	/// <summary>
	/// A unit is about to move (applied by the core map): stop showing it as selected.
	/// </summary>
	public void OnUnitMoving(Core.Unit unit)
	{
		if (Entities.IsEntitySelected(unit.ToNode()))
			HandleDeselecting();
	}

	#region IMapView

	void IMapView.HideVision(IList<Core.Tile> hidden)
	{
		_tileMap.HideVision(hidden);
		_arrows.UpdateReservations();
		_arrows.UpdateCreated();
	}

	void IMapView.ShowVision(Player player, IList<Core.Tile> revealed)
	{
		_tileMap.ShowVision(player, revealed);
		_arrows.UpdateReservations();
		_arrows.UpdateCreated();
	}

	void IMapView.HideOccupation(Core.Entity entity, IList<Core.Tile> left)
	{
		_tileMap.HideOccupation(entity.ToNode(), left);
		_tileMap.Elevatable.ClearCache();
	}

	void IMapView.ShowMove(Core.Unit unit, IList<Core.Tile> path)
	{
		var tiles = path.Select(tile => tile.ToNode()).ToList();
		var globalPath = _tileMap.GetGlobalPositionsFromTiles(tiles).ToList();
		Entities.MoveEntity(unit.ToNode(), globalPath, tiles);
	}

	void IMapView.ShowDragged(Core.Entity entity, IList<Core.Tile> path)
	{
		var node = entity.ToNode();
		if (node.IsSprite is false)
		{
			Entities.AdjustGlobalPosition(node, _tileMap.GetGlobalPositionFromMapPosition(node.EntityPrimaryPosition));
			return;
		}

		// One tile for each step of what drags it: it waits where it stays, in step with it
		var tiles = path.Select(tile => tile.ToNode()).ToList();
		Entities.MoveEntity(node, _tileMap.GetGlobalPositionsFromTiles(tiles).ToList(), tiles);
	}

	void IMapView.ShowPushed(Core.Entity entity, IList<Core.Tile> path) => ((IMapView)this).ShowDragged(entity, path);

	void IMapView.ShowTeleport(Core.Unit unit, Core.Tile from, Core.Tile to)
	{
		var tiles = new List<Tiles.TileInstance> { from.ToNode(), to.ToNode() };
		var globalPath = _tileMap.GetGlobalPositionsFromTiles(tiles).ToList();
		Entities.MoveEntity(unit.ToNode(), globalPath, tiles);
	}

	void IMapView.ShowReservation(Core.Reservation reservation) => _arrows.ShowReservation(reservation);

	void IMapView.HideReservation(Core.Reservation reservation) => _arrows.HideReservation(reservation);

	void IMapView.ShowCandidate(Core.Entity entity)
	{
		var node = entity.ToNode();
		Entities.ShowCandidate(node);
		var globalPosition = _tileMap.GetGlobalPositionFromMapPosition(node.EntityPrimaryPosition);
		Entities.AdjustGlobalPosition(node, globalPosition);
		Entities.RegisterRenderer(node);
		UpdateLines();
	}

	void IMapView.ShowCreated(Core.Actor actor) => Entities.ShowPlaced(actor, true);

	void IMapView.ShowDroppedToLowGround(Core.Entity entity)
	{
		var node = entity.ToNode();
		node.DropDownToLowGround();
		if (entity.Lifecycle.IsBeingDestroyed)
			return;

		Entities.ShowCandidate(node);
		var globalPosition = _tileMap.GetGlobalPositionFromMapPosition(node.EntityPrimaryPosition);
		Entities.AdjustGlobalPosition(node, globalPosition);
		Entities.RegisterRenderer(node);
		UpdateLines();
	}

	void IMapView.ShowOccupation(Core.Entity entity, IList<Core.Tile> occupied)
	{
		if (entity is Core.Unit && entity.ToNode() is UnitNode unit && Entities.IsMoving(unit) is false)
			unit.UpdateElevation();

		if (entity is Core.Doodad && entity.ToNode() is DoodadNode doodad && Entities.IsMoving(doodad) is false)
		{
			if (doodad.IsSprite)
			{
				doodad.TakeLikeness();
				doodad.UpdateElevation();
			}
			Entities.AdjustGlobalPosition(doodad, _tileMap.GetGlobalPositionFromMapPosition(entity.PrimaryPosition));
			if (doodad.IsSprite)
				Entities.RegisterRenderer(doodad);
		}
		
		_tileMap.Elevatable.ClearCache();
		_tileMap.ShowOccupation(entity.ToNode(), occupied);
		_arrows.UpdateCreated();
	}

	#endregion IMapView

	public void HandleEvent(GameLostEvent gameLostEvent)
	{
		var player = Players.Instance.GetByStableId(gameLostEvent.PlayerStableId);
		Entities.RevealOtherPlayersEntities(player);
		
		// TODO handle more players when not 1v1 (only reveal to everyone if the game ended but always
		// to the player who lost)
		_tileMap.RevealMap(true);
	}

	public void HandleDeselecting()
	{
		ClearSecondAim();
		_previews.ClearAim();
		ClearAimedDamage();
		_tileMap.Elevatable.ClearAvailableTiles(false);
		_tileMap.Elevatable.ClearTargetTiles(false);
		_tileMap.Elevatable.ClearPath();
		_arrows.Clear();
		_selectedAbility = null;
		Entities.DeselectEntity();
		_selectionOverlay = SelectionOverlay.None;
	}

	private void HandleFlattenInput()
	{
		if (Input.IsActionJustReleased(Constants.Input.Flatten) is false)
			return;

		ClientState.Instance.ToggleFlattened();
	}

	private void HandleMovementAttackToggle()
	{
		if (Input.IsActionJustReleased(Constants.Input.MovementAttackToggle) is false)
			return;
		
		if (_selectionOverlay is not (SelectionOverlay.Movement or SelectionOverlay.Attack or SelectionOverlay.None)) 
			return;
		
		var entity = Entities.SelectedEntity!;

		var actor = entity as ActorNode;
		var actorHasAnyAttacks = actor != null && (actor.HasMeleeAttack || actor.HasRangedAttack);
		if (actorHasAnyAttacks is false)
			return;
		
		var clientState = ClientState.Instance;
		clientState.ToggleMovementAttackOverlay(entity);
		
		if (clientState.MovementToggled)
		{
			_tileMap.Elevatable.ClearTargetTiles(false);
			ShowMovementOverlay(entity);
			return;
		}

		if (clientState.AttackToggled)
		{
			_tileMap.Elevatable.ClearAvailableTiles(false);
			_tileMap.Elevatable.ClearPath();
			ShowAttackOverlay(actor!);
		}
	}

	private void HandleLeftClick()
	{
		if (_focusedTile.IsWithinTheMap is false)
			return;

		_focusedTile.UpdateTile();

		if (_firstAim is not null && _selectedAbility is { } aimed)
		{
			OnInterfaceAbilitySelected(aimed); // A step back, to the first aim
			return;
		}

		var hoveredEntity = UpdateHoveredEntity(GetGlobalMousePosition(), seesThroughSelected: false);
		if (hoveredEntity is not null 
			|| _selectionOverlay is SelectionOverlay.None or SelectionOverlay.Movement or SelectionOverlay.Attack)
		{
			_tileMap.Elevatable.ClearTargetTiles(false);
			ExecuteEntitySelection(hoveredEntity);
			return;
		}

		if (_selectionOverlay is SelectionOverlay.Target or SelectionOverlay.Placement)
		{
			ExecuteCancellation();
			return;
		}
	}
	
	private ValidationResult HandleRightClick()
	{
		if (_focusedTile.IsWithinTheMap is false)
			return ValidationResult.Invalid("This action is outside of the map boundaries!");

		if (Config.Instance.WaitForCompletedMovement && Entities.EntityMoving)
			return ValidationResult.Invalid("Cannot execute while another unit is moving.");

		if (_selectionOverlay is SelectionOverlay.None)
			return ValidationResult.Invalid("Nothing to execute.");
		
		_focusedTile.UpdateTile();

		var isActionAuthorized = IsActionAuthorizedForCurrentPlayerOnSelectedEntity();
		if (isActionAuthorized.IsValid is false)
			return isActionAuthorized;

		return _selectionOverlay switch
		{
			SelectionOverlay.Movement => ExecuteMovement(),
			SelectionOverlay.Attack => ExecuteAttack(),
			SelectionOverlay.Target => ExecuteTarget(),
			SelectionOverlay.Placement => ExecutePlacement(),
			_ => ValidationResult.Invalid("Nothing to execute.")
		};
	}

	private void ExecuteEntitySelection(bool maintainCurrentlySelectedEntity = false)
	{
		var mousePosition = GetGlobalMousePosition();
		var entity = maintainCurrentlySelectedEntity
			? Entities.SelectedEntity
			: UpdateHoveredEntity(mousePosition);

		if (maintainCurrentlySelectedEntity is false)
			_tileMap.Elevatable.ClearTargetTiles(false);
		
		ExecuteEntitySelection(entity);
	}
	
	private void ExecuteEntitySelection(EntityNode? entity)
	{
		HandleDeselecting();

		if (entity is null)
			return;

		entity = Entities.StandsFor(entity);

		if (entity.IsRevealed() is false)
			return;

		var initialOverlay = entity is ActorNode actor
			? actor.ActionEconomy.CanMove
				? SelectionOverlay.Movement
				: actor.ActionEconomy.CanMeleeAttack || actor.ActionEconomy.CanRangedAttack
					? SelectionOverlay.Attack
					: SelectionOverlay.None
			: SelectionOverlay.None;

		switch (initialOverlay)
		{
			case SelectionOverlay.Movement:
				ClientState.Instance.ResetMovementAttackOverlayToggle(true, entity);
				ShowMovementOverlay(entity);
				break;
			case SelectionOverlay.Attack:
				ClientState.Instance.ResetMovementAttackOverlayToggle(false, entity);
				ShowAttackOverlay(entity);
				break;
			default:
				ClientState.Instance.ResetMovementAttackOverlayToggle(true, entity);
				break;
		}

		_arrows.ShowFor(entity);
		
		Entities.SelectEntity(entity);
	}

	private void ShowMovementOverlay(EntityNode entity)
	{
		if (entity is not UnitNode unit) 
			return;
		
		ShowMovementOverlay(unit);
	}
	
	private void ShowMovementOverlay(UnitNode unit)
	{
		if (unit.ActionEconomy.CanMove is false)
			return;
		
		var size = unit.EntitySize.X;
		var availablePoints = Game.LocalPlayer!.GetMoveTargets(unit.Unit);
		_moveTargets = availablePoints;
		_tileMap.Elevatable.ClearAvailableTiles(false);
		_tileMap.Elevatable.SetAvailableTiles(unit, availablePoints, size, false);
		
		_selectionOverlay = SelectionOverlay.Movement;
	}

	private void ShowAttackOverlay(EntityNode entity)
	{
		if (entity is not ActorNode actor)
			return;

		ShowAttackOverlay(actor);
	}

	private void ShowAttackOverlay(ActorNode actor, bool? showMelee = null)
	{
		if (actor.CanAttack(showMelee) is false)
			return;
		
		_tileMap.Elevatable.ClearTargetTiles(false);
		
		var targetRangedTiles = showMelee is null or false && actor.ActionEconomy.CanRangedAttack
			? actor.GetAttackableTiles(AttackType.Ranged) 
			: [];
		var targetMeleeTiles = showMelee is null or true && actor.ActionEconomy.CanMeleeAttack
			? actor.GetAttackableTiles(AttackType.Melee) 
			: [];
		
		// The order is important here, because melee target tiles should always replace ranged ones when both overlap 
		if (targetRangedTiles.Count > 0)
			_tileMap.Elevatable.SetTargetTiles(targetRangedTiles, false, false, 
				actor.Actor.AttacksOnlyTiles(AttackType.Ranged)
					? ElevatableTiles.TargetPurpose.AbilityOnTiles
					: ElevatableTiles.TargetPurpose.AttackRanged);
		if (targetMeleeTiles.Count > 0)
			_tileMap.Elevatable.SetTargetTiles(targetMeleeTiles, false, false, 
				actor.Actor.AttacksOnlyTiles(AttackType.Melee)
					? ElevatableTiles.TargetPurpose.AttackMeleeOnTiles
					: ElevatableTiles.TargetPurpose.AttackMelee);
		
		_selectionOverlay = SelectionOverlay.Attack;
	}
	
	private void ExecuteCancellation()
	{
		ClearSecondAim();
		_previews.ClearAim();
		ClearAimedDamage();
		Pathfinding.ClearCache();
		_tileMap.Elevatable.ClearCache();
		_tileMap.Elevatable.ClearTargetTiles(false);
		Entities.CancelPlacement();
		_previousBuildSelection = (null, null);
		_selectedAbility = null;
		_focusedTile.Enable();
		ExecuteEntitySelection(true);
	}

	private ValidationResult ExecuteMovement()
	{
		var turn = IsTurnOf(Entities.SelectedEntity!);
		if (turn.IsValid is false)
			return turn;
		
		// Only units have move targets (see Movement.GetMoveTargets)
		if (Entities.SelectedEntity is not UnitNode selectedUnit || _focusedTile.CurrentTile is null)
			return ValidationResult.Invalid("The target tile is outside of the available movement range.");

		// TODO automatically move and melee attack enemy unit; ranged attacks are more tricky

		var clicked = _focusedTile.CurrentTile.Point;
		var result = Game.LocalPlayer!.RequestMove(selectedUnit.Unit,
			Game.Movement.TargetCovering(selectedUnit.Unit, clicked, _moveTargets) ?? clicked);
		if (result.IsValid is false)
			return result;
		
		HandleDeselecting();
		
		return ValidationResult.Valid;
	}

	private ValidationResult ExecuteAttack()
	{
		if (_focusedTile.CurrentTile is not { } focusedTile
		    || focusedTile.TargetType is TargetType.None
		    || Entities.SelectedEntity is not { } selectedEntity)
			return ValidationResult.Invalid("Invalid attack target.");
		
		var turn = IsTurnOf(selectedEntity);
		if (turn.IsValid is false)
			return turn;

		var attackType = focusedTile.TargetType is TargetType.Melee ? AttackType.Melee : AttackType.Ranged;
		
		if (selectedEntity is not ActorNode selectedActor) // TODO how would doodads be able to execute attack?
			return ValidationResult.Invalid("This unit cannot attack!");

		if (selectedActor.Actor.OverrideOf(attackType) is { TargetsTiles: true })
		{
			var onTile = Game.LocalPlayer!.RequestAttack(selectedActor.Actor, focusedTile.Tile, attackType);
			if (onTile.IsValid || selectedActor.Actor.AttacksOnlyTiles(attackType))
				return onTile;
		}

		return Entities.HoveredEntity is { } targetEntity
			? Game.LocalPlayer!.RequestAttack(selectedActor.Actor, targetEntity.Entity, attackType)
			: ValidationResult.Invalid("Invalid attack target.");
	}

	private ValidationResult ExecuteTarget()
	{
		if (_selectedAbility is PassiveNode)
			return ValidationResult.Invalid("Cannot execute a passive ability.");
		
		if (_selectedAbility is TargetNode { Ability: Core.Target { HasSecondAim: true } twice } && _firstAim is null)
			return ExecuteFirstAim(twice);

		var player = Game.LocalPlayer!;
		ValidationResult? result = _selectedAbility switch
		{
			TargetNode { Ability: Core.Target { HasSecondAim: true } second } => player.UseTarget(second,
				_focusedTile.CurrentTile?.Tile, _firstAim?.Entity),
			TargetNode target => player.UseTarget((Core.Target)target.Ability, _focusedTile.CurrentTile?.Tile,
				Entities.HoveredEntity?.Entity),
			BuildNode build => player.HelpBuild((Core.Build)build.Ability, Entities.HoveredEntity?.Entity),
			_ => null
		};

		if (result is not { } activation)
		{
			ExecuteCancellation();
			return ValidationResult.Invalid("This ability cannot target an area.");
		}
		
		if (activation.IsValid is false)
			return activation;
		
		ExecuteCancellation();
		return ValidationResult.Valid;
	}
	
	/// <summary>
	/// The hovered entity is selected as the ability's first aim, if it can be: the tiles its second aim can select are shown
	/// around it.
	/// </summary>
	private ValidationResult ExecuteFirstAim(Core.Target ability)
	{
		var aimedAt = Entities.HoveredEntity;
		var result = ability.ValidateFirstAim(aimedAt?.Entity);
		if (result.IsValid is false || aimedAt is null)
			return result;

		_previews.ClearAim();
		ClearAimedDamage();
		_firstAim = aimedAt;
		_tileMap.Elevatable.ClearTargetTiles(false);
		_tileMap.Elevatable.SetTargetTiles(ability.GetSecondTargetPositions(aimedAt.Entity)
			.Select(_tileMap.GetHighestTile).WhereNotNull(), false, false, ElevatableTiles.TargetPurpose.AbilityOnTiles);
		return ValidationResult.Valid;
	}

	/// <summary>What the ability would create at the focused tile is shown there, once its first aim is done.</summary>
	private void UpdateSecondAim()
	{
		if (_firstAim is not null && (IsInstanceValid(_firstAim) is false || _firstAim.IsBeingDestroyed))
		{
			ExecuteCancellation(); // Nothing to aim around anymore
			return;
		}

		if (_firstAim is not null && _selectedAbility is TargetNode { Ability: Core.Target ability }
		                          && _focusedTile.IsWithinTheMap && _focusedTile.CurrentTile is { } tile)
			_creationPreview.Show(ability, _firstAim.Entity, tile.Tile);
		else
			_creationPreview.Clear();
	}

	private void ClearSecondAim()
	{
		_firstAim = null;
		// ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
		_creationPreview?.Clear();
	}

	private ValidationResult ExecutePlacement()
	{
		if (_selectedAbility is not BuildNode buildAbility)
		{
			ExecuteCancellation();
			return ValidationResult.Invalid("This ability cannot execute placement action.");
		}

		var result = Entities.ConfirmPlacement();
		if (result.IsValid is false)
		{
			// The build was not activated (the entity is still being placed), or it could not become a candidate
			if (Entities.EntityInPlacement is null || Entities.EntityInPlacement.IsBeingDestroyed)
				ExecuteCancellation();
			return result;
		}

		if (Input.IsActionPressed(Constants.Input.RepeatPlacement) && _previousBuildSelection.Item1 != null)
		{
			OnInterfaceSelectedToBuild(_previousBuildSelection.Item1, _previousBuildSelection.Item2!);
			return ValidationResult.Valid;
		}

		ExecuteCancellation();
		return ValidationResult.Valid;
	}

	/// <param name="seesThroughSelected">
	/// Whether a tile the selected unit can move to is hovered rather than the unit's own sprite covering it.
	/// </param>
	private EntityNode? UpdateHoveredEntity(Vector2 mousePosition, bool seesThroughSelected = true)
	{
		if (_hoveredInitiativePanelActor != null)
		{
			_focusedTile.FocusEntity(_hoveredInitiativePanelActor);
			_focusedTile.UpdateTile();
			return Entities.TryHoveringEntity(_hoveredInitiativePanelActor) 
				? Entities.HoveredEntity 
				: null;
		}
		
		if (_focusedTile.IsWithinTheMap is false)
			return null;

		var topEntity = Entities.GetTopEntity(mousePosition);

		if (topEntity != null 
		    && topEntity.IsRevealed() 
		    && (seesThroughSelected && IsMoveTargetBehindSelected(topEntity)) is false
		    && Input.IsActionPressed(Constants.Input.FocusSelection) is false)
		{
			_focusedTile.FocusEntity(topEntity);
			_focusedTile.UpdateTile();

			if (Entities.IsEntityHovered(topEntity) is false)
				Entities.TryHoveringEntity(topEntity);
				
			return topEntity;
		}

		if (_focusedTile.CurrentTile!.Tile.Reservation is { } reservation && _arrows.IsSeen(reservation)
		    && reservation.HoverTarget.ToNode() is var hoverTarget
		    && (Entities.IsEntityHovered(hoverTarget) || Entities.TryHoveringEntity(hoverTarget)))
		{
			_focusedTile.StopEntityFocus();
			return Entities.HoveredEntity;
		}

		// Players never target a doodad: while aiming, only what can be targeted is hovered
		var entityWasHovered = Entities.TryHoveringEntityOn(_focusedTile.CurrentTile!, 
			_selectionOverlay is SelectionOverlay.None or SelectionOverlay.Movement);
		_focusedTile.StopEntityFocus(); // TODO remove flashing when focusing from one entity to another

		return entityWasHovered ? Entities.HoveredEntity : null;
	}

	/// <summary>
	/// Whether the entity is the selected unit about to move and its sprite covers a tile it can move to under the mouse
	/// (a large unit covers most of the tiles next to it).
	/// </summary>
	private bool IsMoveTargetBehindSelected(EntityNode entity)
		=> _selectionOverlay is SelectionOverlay.Movement
		   && Entities.IsEntitySelected(entity)
		   && _tileMap.Elevatable.GetElevationAndAvailableTileAtMousePosition() is (_, { } tile)
		   && tile.Position.Equals(entity.EntityPrimaryPosition) is false;

	private void UpdateTargetedEntity(EntityNode? target, EntityNode? source)
	{
		if (target is null || source is null || target.InstanceId.Equals(source.InstanceId) 
		    || _focusedTile.CurrentTile is null)
			return;

		var attackType = _focusedTile.CurrentTile.TargetType is TargetType.Melee ? AttackType.Melee : AttackType.Ranged; 
		ClientState.Instance.RaiseEntityTargeted(target, source, attackType);
	}

	private Vector2Int GetMapPositionFromMousePosition()
		=> _tileMap.GetMapPositionFromGlobalPosition(GetGlobalMousePosition());

	
	private ValidationResult IsActionAuthorizedForCurrentPlayerOnSelectedEntity() 
		=> Game.LocalPlayer!.CanActWith(Entities.SelectedEntity?.Entity);

	/// <summary>Moving and attacking need the selected actor's turn (see <see cref="LocalPlayer.IsTurnOf"/>).</summary>
	private ValidationResult IsTurnOf(EntityNode entity) => entity is ActorNode actor
		? Game.LocalPlayer!.IsTurnOf(actor.Actor)
		: ValidationResult.Invalid("It is not your turn!");

	private void ResetLines()
	{
		foreach (var node in _lines.GetChildren())
			node.QueueFree();
	}

	private void UpdateLines()
	{
		if (Log.DebugEnabled is false || DebugLinesEnabled is false)
			return;

		ResetLines();

		const int size = 2;
		const int team = 1;

		for (var x = 0; x < 10; x++)
		{
			for (var y = 0; y < 10; y++)
			{
				var position = new Vector2Int(x, y);
				var tile = _tileMap.GetHighestTile(position);
				if (tile is null || tile.Point.IsImpassable)
					continue;

				for (var offsetX = -1; offsetX < 2; offsetX++)
				{
					for (var offsetY = -1; offsetY < 2; offsetY++)
					{
						var adjacentPosition = position + new Vector2Int(offsetX, offsetY);
						var adjacentTile = _tileMap.GetHighestTile(adjacentPosition);
						if (adjacentTile is null)
							continue;

						if (Pathfinding.IsConnectionTraversable(tile.Point, adjacentTile.Point, 
							    LowHighGroundConnector.Default, team, size) is false
							|| tile.Point.IsImpassable)
							continue;

						var line = new Line2D();
						line.Width = 1;
						line.ZIndex = Constants.OnTopZIndex;
						line.Points =
						[
							_tileMap.GetGlobalPositionFromMapPosition(position) - Position,
							_tileMap.GetGlobalPositionFromMapPosition(adjacentPosition) - Position
						];
						_lines.AddChild(line);
					}
				}
			}
		}
	}

	protected override void OnActionStarted(ActorNode actor)
	{
		base.OnActionStarted(actor);

		if (Game.LocalPlayer!.Owns(actor.Entity) is false)
			return;
		
		ExecuteEntitySelection(actor);
	}

	private void OnNewTileFocused(Vector2Int mapPosition, Terrain terrain, IList<EntityNode>? entities)
	{
		UpdateAimedPreview();
		if (_focusedTile.IsWithinTheMap is false && _hoveredInitiativePanelActor is null)
			return;

		var occupant = _hoveredInitiativePanelActor ?? entities?.LastOrDefault();
		if (occupant is not null)
			occupant = Entities.StandsFor(occupant);

		if (occupant is null || occupant.IsRevealed() is false)
		{
			_tileMap.Elevatable.ClearAvailableTiles(true);
			return;
		}

		if (occupant is UnitNode unit)
		{
			if (Entities.IsEntitySelected(unit))
				return;
			
			var temporaryAvailablePoints = Game.Movement.GetReach(unit.Unit);

			// TODO also show target hovering tiles
			_tileMap.Elevatable.SetAvailableTiles(unit, temporaryAvailablePoints, unit.EntitySize.X, true);
		}
		else
			_tileMap.Elevatable.ClearAvailableTiles(true);
	}

	private void OnEntitiesMovementFinished(EntityNode entity)
	{
		var globalPosition = _tileMap.GetGlobalPositionFromMapPosition(entity.EntityPrimaryPosition);
		Entities.AdjustGlobalPosition(entity, globalPosition);
		Entities.RegisterRenderer(entity);
		UpdateLines();
	}
	
	private void OnEntitiesNewPositionOccupied(EntityNode entity)
	{
		var globalPosition = _tileMap.GetGlobalPositionFromMapPosition(entity.EntityPrimaryPosition);
		Entities.AdjustGlobalPosition(entity, globalPosition);
		Entities.RegisterRenderer(entity);
		UpdateLines();
	}
	
	private void OnCoreEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours) 
	    => OnEntityDestroyed(entity.ToNode(), source?.ToNode(), triggersOnDeathBehaviours);

	/// <summary>
	/// The selected entity deselected as it was destroyed, if any (a replacement may take its selection).
	/// </summary>
	private Core.Entity? _deselectedAsDestroyed;

	private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
	{
		_arrows.UpdateCreated();
		if (Entities.IsEntitySelected(entity) is false)
			return;

		HandleDeselecting();
		_deselectedAsDestroyed = entity.Entity;
	}

	/// <summary>
	/// An entity that took the place of the one selected (e.g. a unit turning into another) is selected instead.
	/// </summary>
	private void OnCoreEntityReplaced(Core.Entity replaced, Core.Entity by)
	{
		if (replaced.Equals(_deselectedAsDestroyed) is false)
			return;

		_deselectedAsDestroyed = null;
		ExecuteEntitySelection(by.ToNode());
	}

	/// <summary>The player ended the planning phase: what they were aiming or placing can't be ordered any more.</summary>
	private void OnPlanningPhaseEndRequested(PlanningPhaseEndedRequestEvent @event)
	{
		if (_selectionOverlay is SelectionOverlay.Target or SelectionOverlay.Placement)
			ExecuteCancellation();
	}

	internal void OnMouseLeftReleasedWithoutDrag()
	{
		HandleLeftClick();
	}

	internal void OnMouseRightReleasedWithoutExamine()
	{
		var result = HandleRightClick();
		
		if (result.IsValid is false)
			ClientState.Instance.RaiseValidationError(result.Message);
	}

	internal void OnInterfaceSelectedToBuild(BuildNode buildAbility, EntityId entityId)
	{
		_previousBuildSelection = (buildAbility, entityId);

		Entities.CancelPlacement();
		_tileMap.Elevatable.ClearAvailableTiles(false);
		_tileMap.Elevatable.ClearTargetTiles(false);
		_tileMap.Elevatable.ClearPath();
		_focusedTile.Disable();

		var targetTiles = ((IAbilityHasTargetArea)buildAbility).GetTargetTiles(Entities.SelectedEntity!)?
			                  .Select(tile => tile.ToNode())
		                  ?? buildAbility.GetTargetPositions(Entities.SelectedEntity!)
			                  .Select(position => _tileMap.GetTile(position, false))
			                  .WhereNotNull();
		var wholeMapIsTargeted = buildAbility.WholeMapIsTargeted();
		_tileMap.Elevatable.SetTargetTiles(targetTiles, wholeMapIsTargeted, false, 
			ElevatableTiles.TargetPurpose.Placement);
		var entity = Entities.SetEntityForPlacement(buildAbility, entityId);

		_selectedAbility = buildAbility;
		_selectionOverlay = SelectionOverlay.Placement;
		EntityIsBeingPlaced(entity);
	}

	internal void OnInterfaceSelectedToResearch(ResearchNode buildAbility, ResearchId researchId)
	{
		var result = Game.LocalPlayer!.Research((Core.Research)buildAbility.Ability, researchId);

		if (result.IsValid is false) 
			ClientState.Instance.RaiseValidationError(result.Message);
		
		ExecuteCancellation();
	}

	internal void OnEntityPlaced()
	{
		if (_selectionOverlay is SelectionOverlay.Placement)
			return;

		ExecuteCancellation();
	}

	internal void OnInterfaceAttackSelected(bool started, AttackType? attackType)
	{
		if (_selectionOverlay is SelectionOverlay.None or SelectionOverlay.Placement 
		    || Entities.SelectedEntity is not ActorNode actor)
			return;

		var clientState = ClientState.Instance;
		
		if (started is false)
		{
			if (clientState.AttackToggled)
				clientState.ToggleMovementAttackOverlay(actor);
			
			_tileMap.Elevatable.ClearTargetTiles(false);
			ShowMovementOverlay(actor);
			return;
		}
		
		if (clientState.MovementToggled)
			clientState.ToggleMovementAttackOverlay(actor);
		
		_tileMap.Elevatable.ClearAvailableTiles(false);
		_tileMap.Elevatable.ClearPath();
		bool? showMelee = attackType switch
		{
			null => null,
			_ when attackType.Equals(AttackType.Ranged) => false,
			_ when attackType.Equals(AttackType.Melee) => true,
			_ => null,
		};
		ShowAttackOverlay(actor, showMelee);
	}

	internal void OnInitiativePanelActorHovered(ActorNode? actor)
	{
		if (actor?.IsRevealed() is false)
			return;
		
		_hoveredInitiativePanelActor = actor;
	}

	internal void OnInitiativePanelActorSelected(ActorNode? actor)
	{
		if (actor?.IsRevealed() is false)
			return;
		
		ExecuteEntitySelection(actor);
	}

	/// <summary>The actor is selected, if any; either way what was being aimed or placed no longer is.</summary>
	internal void GoOnTo(ActorNode? actor)
	{
		if (_selectionOverlay is SelectionOverlay.Target or SelectionOverlay.Placement)
			ExecuteCancellation();

		if (actor is not null)
			ExecuteEntitySelection(actor);
	}

	internal void OnInterfaceAbilitySelected(IAbilityNode ability)
	{
		ClearSecondAim();
		if (ability is IAbilityHasTargetArea abilityWithTargetArea)
		{
			_tileMap.Elevatable.ClearAvailableTiles(false);
			_tileMap.Elevatable.ClearTargetTiles(false);
			_tileMap.Elevatable.ClearPath();
			
			var targetsTiles = ability is TargetNode { TargetsTiles: true };
			var tiles = abilityWithTargetArea.GetTargetTiles(Entities.SelectedEntity!)?.Select(tile => tile.ToNode())
			            ?? abilityWithTargetArea.GetTargetPositions(Entities.SelectedEntity!)
				            .Select(position => targetsTiles
					            ? _tileMap.GetHighestTile(position)
					            : _tileMap.GetTile(position, false))
				            .WhereNotNull();
			var wholeMapIsTargeted = abilityWithTargetArea.WholeMapIsTargeted();
			var targetPurpose = ability switch
			{
				BuildNode => ElevatableTiles.TargetPurpose.Placement,
				_ when targetsTiles => ElevatableTiles.TargetPurpose.AbilityOnTiles,
				_ => ElevatableTiles.TargetPurpose.Ability
			};
			
			_tileMap.Elevatable.SetTargetTiles(tiles, wholeMapIsTargeted, false, targetPurpose);
			_selectionOverlay = SelectionOverlay.Target;
		}

		_selectedAbility = ability;
		UpdateAimedPreview();
	}

	internal void OnInterfaceAbilityDeselected() => ExecuteCancellation();

	/// <summary>
	/// The previews of the target ability being aimed, around the focused tile: its areas, and the damage it would do
	/// there (to the hovered entity for an ability aimed at entities), within its target area.
	/// </summary>
	private void UpdateAimedPreview()
	{
		if (_selectionOverlay is SelectionOverlay.Target
		    && _selectedAbility is TargetNode { IsUsedFromItsButton: true } target
		    && _focusedTile.IsWithinTheMap && _focusedTile.CurrentTile is { } tile)
			_previews.Aim((Core.Target)target.Ability, tile.Tile);
		else
		{
			_previews.ClearAim();
			UpdateAimedDamage(null);
		}
	}

	private void ClearAimedDamage()
	{
		if (_aimedDamageFor is null)
			return;

		_aimedDamageFor = null;
		ClientState.Instance.RaiseAbilityDamagePreviewed([]);
	}

	/// <summary>What the damage preview was last shown for (none: nothing is shown).</summary>
	private (object Ability, Core.Tile? Tile, EntityNode? Entity, int Events)? _aimedDamageFor;

	/// <summary>
	/// The damage the target ability being aimed would do, at the focused tile or to the hovered entity (within its target
	/// area), shown anew when one of them or the game changed.
	/// </summary>
	private void UpdateAimedDamage(EntityNode? hovered)
	{
		if (_selectionOverlay is not SelectionOverlay.Target || _firstAim is not null
		    || _selectedAbility is not TargetNode { IsUsedFromItsButton: true } target
		    || _focusedTile.IsWithinTheMap is false || _focusedTile.CurrentTile is not { } tile)
		{
			ClearAimedDamage();
			return;
		}

		var ability = (Core.Target)target.Ability;
		var key = ((object)ability, ability.TargetsTiles ? tile.Tile : null, ability.TargetsTiles ? null : hovered,
			Game.Events.Events.Count);
		if (_aimedDamageFor.Equals(key))
			return;

		_aimedDamageFor = key;
		ClientState.Instance.RaiseAbilityDamagePreviewed(DamagePreviewOf(ability, tile.Tile, hovered?.Entity));
	}

	private List<(EntityNode Entity, int Damage, bool IsLethal)> DamagePreviewOf(Core.Target ability, Core.Tile tile,
		Core.Entity? hovered)
	{
		var aimedTile = ability.TargetsTiles ? tile : null;
		var entity = ability.TargetsTiles ? null : hovered;
		if (ability.IsWithinTargetArea(aimedTile, entity) is false)
			return [];

		return ability.PreviewDamage(aimedTile, entity)
			.Select(pair => (Entity: pair.Key.ToNode(), pair.Value.Damage, pair.Value.IsLethal))
			.Where(preview => preview.Entity.IsRevealed())
			.ToList();
	}
}
