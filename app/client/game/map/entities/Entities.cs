using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using Newtonsoft.Json;

/// <summary>
/// Parent of all entities (units & structures) and their rendering on the map.
/// </summary>
public partial class Entities : Node2D, IEntityQueries
{
    public event Action<EntityPlacedRequestEvent> EntityPlaced = delegate { };
    public event Action<EntityCandidatePlacementCancelledEvent> CandidatePlacementCancelled = delegate { };
    public event Action<AbilityExecutionRequestedEvent> AbilityExecutionRequested = delegate { };
    public event Action<AbilityExecutionCompletedEvent> AbilityExecutionCompleted = delegate { };
    public event Action<EntityNode> MovementFinished = delegate { };
    public event Action<EntityNode> NewPositionOccupied = delegate { };
    public event Action<EntityNode> EntitySelected = delegate { };
    public event Action<EntityNode> EntityDeselected = delegate { };

    public bool EntitiesBeingDestroyed => _entitiesBeingDestroyed.Count != 0;
    public bool EntityMoving { get; private set; } = false;
    public EntityNode? SelectedEntity { get; private set; } = null;
    public EntityNode? EntityInPlacement { get; private set; } = null;
    public EntityNode? HoveredEntity { get; private set; } = null;
    
    private EntityRenderers _renderers = null!;
    private Node2D _units = null!;
    private Node2D _structures = null!;
    private InitiativeOrder _initiativeOrder = null!;

    private readonly Dictionary<Guid, EntityNode> _entitiesByIds = new();
    private readonly List<EntityNode> _entitiesBeingDestroyed = [];

    public override void _Ready()
    {
        _renderers = GetNode<EntityRenderers>(nameof(EntityRenderers));
        _units = GetNode<Node2D>("Units");
        _structures = GetNode<Node2D>("Structures");

        NewPositionOccupied += _renderers.UpdateSorting;
    }
    
    private GameContext _context = null!;
    
    /// <summary>
    /// Called when the map is created, before any entity exists.
    /// </summary>
    public void SetContext(GameContext context)
    {
        _context = context;
        _context.EntityRegistry.Added += OnEntityAdded;
    }
    
    public void Initialize()
    {
        _initiativeOrder = new InitiativeOrder(Players.Instance.GetAll());
        
    }

    public override void _ExitTree()
    {
        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        if (_context is not null)
            _context.EntityRegistry.Added -= OnEntityAdded;

        NewPositionOccupied -= _renderers.UpdateSorting;
        
        foreach (var unit in _units.GetChildren().OfType<UnitNode>())
        {
            unit.FinishedMoving -= OnEntityFinishedMoving;
            unit.Destroyed -= OnEntityDestroyed;
            unit.Abilities.ExecutionRequested -= OnAbilityExecutionRequested;
        }
        foreach (var structure in _structures.GetChildren().OfType<StructureNode>())
        {
            structure.Destroyed -= OnEntityDestroyed;
            structure.Abilities.ExecutionRequested -= OnAbilityExecutionRequested;
        }
        
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (EntitiesBeingDestroyed)
            return;
        
        if (Input.IsActionJustPressed(Constants.Input.Rotate) && EntityInPlacement is ActorNode actor) 
            actor.Rotate();
        
        if (EntityMoving || EntityInPlacement != null)
            _renderers.UpdateSorting();
    }
    
    #region Setup Starting Entities

    public void SetupStartingEntities(Area startingArea, FactionId factionId)
    {
        var mapSize = _context.Session.MapSize.ToGodotVector2();
        var mapCenter = new Vector2((mapSize.X - 1) / 2f, (mapSize.Y - 1) / 2f);

        var startingRect = startingArea.ToGodotRect2();
        var startingRectCenter = startingRect.GetCenter();

        var toMapCenter = (mapCenter - startingRectCenter).Normalized();
        var facing = GetRotationFacingTowards(toMapCenter);

        var startingPositions = startingArea.ToVectors();
        var orderedPositions = GetPositionsFarthestFromMapCenter(startingPositions, mapCenter, 
            startingRectCenter);

        var data = ContentData.Instance;
        var startingEntities = data.Blueprint.Factions.First(x => x.Id.Equals(factionId))
            .StartingEntities;

        for (var i = 0; i < startingEntities.Count; i++)
        {
            var entityBlueprint = data.GetEntityBlueprintById(startingEntities[i]);
            var seedIndex = i % orderedPositions.Count;
            PlaceEntityUntilSuccessful(entityBlueprint, orderedPositions[seedIndex], facing, mapCenter, 
                startingRectCenter);
        }
    }

    private static IsometricRotation GetRotationFacingTowards(Vector2 target)
    {
        if (Mathf.Abs(target.X) > Mathf.Abs(target.Y))
        {
            return target.X > 0
                ? IsometricRotation.BottomRight
                : IsometricRotation.TopLeft;
        }

        return target.Y > 0
            ? IsometricRotation.BottomLeft
            : IsometricRotation.TopRight;
    }
    
    private static List<Vector2Int> GetPositionsFarthestFromMapCenter(IEnumerable<Vector2Int> positions, 
        Vector2 mapCenter, Vector2 startingRectCenter) => positions
        .OrderByDescending(p => p.ToGodotVector2().DistanceSquaredTo(mapCenter))
        .ThenBy(p => p.ToGodotVector2().DistanceSquaredTo(startingRectCenter))
        .ThenBy(p => p.X)
        .ThenBy(p => p.Y)
        .ToList();
    
    private void PlaceEntityUntilSuccessful(
        Data.Entity blueprint,
        Vector2Int seedPosition,
        IsometricRotation facing,
        Vector2 mapCenter,
        Vector2 startingRectCenter)
    {
        if (PlaceEntity(blueprint, seedPosition, facing) is not null)
            return;

        var mapSize = _context.Session.MapSize;
        const int maxPlacementRadius = 10;
        for (var radius = 1; radius < maxPlacementRadius; radius++)
        {
            var circle = new Circle(radius, radius - 1);
            var positions = circle.ToPositions(seedPosition, mapSize);
            var orderedPositions = GetPositionsFarthestFromMapCenter(positions, mapCenter, 
                startingRectCenter);
            
            foreach (var position in orderedPositions)
            {
                if (PlaceEntity(blueprint, position, facing) is not null)
                    return;
            }
        }
    }

    #endregion Setup Starting Entities

    public EntityNode? GetEntityById(Guid instanceId) => GetEntityByInstanceId(instanceId);

    public EntityNode? GetEntityByInstanceId(Guid instanceId) => _entitiesByIds.ContainsKey(instanceId)
        ? _entitiesByIds[instanceId]
        : null;

    public IEnumerable<EntityNode> GetEntities() => _entitiesByIds.Values;

    public IList<ActorNode> GetActorsSortedByInitiative()
    {
        var finalOrder = _initiativeOrder.Sort(
            _entitiesByIds.Values.OfType<ActorNode>(),
            actor => actor.Actor,
            actor => _entitiesBeingDestroyed.Contains(actor)
                     || actor.WorkingOn.Any(ability => ability.ConsumesAction
                                                       && ability.Timing.Equals(TurnPhase.Planning)),
            Config.Instance.DeterministicInitiative);
        
        if (Log.DebugEnabled)
            Log.Info(nameof(Entities), nameof(GetActorsSortedByInitiative), 
                $"Final order of actors sorted by initiative: {JsonConvert.SerializeObject(finalOrder
                    .Select(x => new
                     {
                         Id = x.InstanceId, 
                         Name = x.DisplayName, 
                         Position = x.EntityPrimaryPosition,
                         Initiative = x.Initiative?.CurrentAmount,
                     }).ToList())}");
        
        return finalOrder;
    }

    public IList<EntityNode> GetCandidateEntities() => _entitiesByIds.Values
        .Where(e => e.IsCandidate())
        .ToList();

    public void AdjustGlobalPosition(EntityNode entity, Vector2 globalPosition) => entity.SnapTo(globalPosition);

    public void SelectEntity(EntityNode entity)
    {
        if (IsEntitySelected())
            SelectedEntity!.SetSelected(false);

        SelectedEntity = entity;
        SelectedEntity.SetSelected(true);
        EntitySelected(entity);
    }

    public void DeselectEntity()
    {
        if (IsEntitySelected() is false) 
            return;

        var unselectedEntity = SelectedEntity;
        unselectedEntity!.SetSelected(false);
        SelectedEntity = null;
        
        EntityDeselected(unselectedEntity);
    }

    public bool IsEntitySelected() => SelectedEntity != null;

    public bool IsEntitySelected(EntityNode entity) => IsEntitySelected() && SelectedEntity!.Equals(entity);

    public bool IsEntityHovered()
    {
        if (HoveredEntity is null)
            return false;

        if (HoveredEntity.IsBeingDestroyed)
        {
            HoveredEntity = null;
            return false;
        }

        return true;
    }

    public bool IsEntityHovered(EntityNode entity) => IsEntityHovered() && HoveredEntity!.Equals(entity);

    public bool TryHoveringEntity(EntityNode entity)
    {
        HoveredEntity?.SetTileHovered(false);
        entity.SetTileHovered(true);
        HoveredEntity = entity;
        return true;
    }
    
    public bool TryHoveringEntityOn(Tiles.TileInstance tile)
    {
        var occupationExists = tile.IsOccupied();
        var occupantEntity = tile.GetLastOccupantOrNull();

        if (occupantEntity?.IsRevealed() is false)
            return false;
        
        if (occupationExists && IsEntityHovered(occupantEntity!))
            return true;

        HoveredEntity?.SetTileHovered(false);

        if (occupationExists)
        {
            occupantEntity?.SetTileHovered(true);
            HoveredEntity = occupantEntity;
            return true;
        }
        
        HoveredEntity = null;
        return false;
    }
    
    public EntityNode? GetTopEntity(Vector2 globalPosition)
    {
        var topZ = float.NegativeInfinity;
        EntityNode? topEntity = null;

        var colliders = Colliders.GetAt(globalPosition, GetWorld2D());
        
        foreach (var collider in colliders)
        {
            if ((collider.GetParent().GetParent() is EntityNode entity) is false)
                continue;

            if (entity.Renderer.ContainsSpriteAt(globalPosition) is false)
                continue;

            if (entity.Renderer.ZIndex <= topZ) 
                continue;
            
            topZ = entity.Renderer.ZIndex;
            topEntity = entity;
        }
        
        if (topEntity is not null && Log.VerboseDebugEnabled)
            Log.Info(nameof(Entities), nameof(GetTopEntity), 
                $"Found {nameof(topEntity)} '{topEntity}' (is revealed {topEntity.IsRevealed()}) from {nameof(colliders)} " +
                $"'{string.Join(", ", colliders.Select(c => c.GetParent().GetParent().ToString()))}'");

        return topEntity;
    }
    
    public float MoveEntity(EntityNode entity, IList<Vector2> globalPath, IList<Tiles.TileInstance> path)
    {
        EntityMoving = true;
        var movementSpent = entity.MoveUntilFinished(globalPath, path);
        return movementSpent;
    }
    
    public void RegisterRenderer(EntityNode entity)
    {
        _renderers.RegisterRenderer(entity.Renderer);
        _renderers.UpdateSorting();
    }

    public EntityNode SetEntityForPlacement(EntityId entityId, bool canBePlacedOnTheWholeMap, IList<Payment> cost)
    {
        var player = Players.Instance.Current;
        var newEntityBlueprint = ContentData.Instance.GetEntityBlueprintById(entityId);
        var newEntity = InstantiateEntity(newEntityBlueprint, player, cost);
        
        newEntity.SetForPlacement(canBePlacedOnTheWholeMap);
        EntityInPlacement = newEntity;
        
        _renderers.RegisterRenderer(EntityInPlacement.Renderer);
        
        return newEntity;
    }

    public void UpdateEntityInPlacement(Vector2Int mapPosition, Vector2 globalPosition)
    {
        if (EntityInPlacement is null)
            return;
        
        EntityInPlacement.EntityPrimaryPosition = mapPosition;
        EntityInPlacement.SnapTo(globalPosition);
        EntityInPlacement.DeterminePlacementValidity(true, true);
    }

    public void CancelPlacement()
    {
        EntityInPlacement?.Destroy(null);
        EntityInPlacement = null;
    }

    public void DropDownToLowGround(IEnumerable<EntityNode> entities)
    {
        foreach (var entity in entities)
        {
            entity.DropDownToLowGround();
            if (entity.IsBeingDestroyed)
            {
                _renderers.UnregisterRenderer(entity.Renderer);
                continue;
            }
            
            NewPositionOccupied(entity);
        }
    }

    public void HandleCancelledEntities(IEnumerable<Guid> candidateEntities)
    {
        foreach (var cancelledCandidate in candidateEntities)
        {
            if (_entitiesByIds.TryGetValue(cancelledCandidate, out var entity) is false)
                continue;

            if (entity.IsCandidate() is false)
                continue;
            
            entity.Destroy(null);
        }
    }

    public void OnCandidatePlacementCancelled(EntityNode entity)
    {
        if (Players.Instance.IsActionAllowedForCurrentPlayerOn(entity) is false)
            return;
        
        HandleCancelledEntities([entity.InstanceId]);
        CandidatePlacementCancelled(new EntityCandidatePlacementCancelledEvent
        {
            InstanceId = entity.InstanceId,
            PlayerStableId = entity.Player.StableId
        });
    }

    public void DestroyPlayerEntities(Player player)
    {
        foreach (var entity in _entitiesByIds.Values.ToList())
        {
            if (entity.Player.Equals(player))
                entity.Destroy(null);
            else 
                entity.SetRevealed(true); // TODO see ClientMap handling of GameLostEvent
        }
    }

    public void HandleEvent(AbilityExecutionRequestedEvent @event)
    {
        var sourceActor = GetEntityByInstanceId(@event.SourceActorId) as ActorNode;
        if (sourceActor is null)
        {
            Log.Info(nameof(Entities), $"{nameof(HandleEvent)}.{nameof(AbilityExecutionRequestedEvent)}", 
                $"Could not apply {nameof(AbilityExecutionRequestedEvent)} because {nameof(sourceActor)} " +
                $"'{@event.SourceActorId}' entity was null.");
            return;
        }

        var ability = sourceActor.Abilities.GetById(@event.AbilityId);
        if (ability is null)
        {
            Log.Info(nameof(Entities), $"{nameof(HandleEvent)}.{nameof(AbilityExecutionRequestedEvent)}", 
                $"Could not apply {nameof(AbilityExecutionRequestedEvent)} because {nameof(ability)} " +
                $"'{@event.AbilityId}' was not found for {nameof(sourceActor)} '{@event.SourceActorId}'.");
            return;
        }
        
        ability.OnExecutionRequested(@event.Focus);
        AbilityExecutionCompleted(new AbilityExecutionCompletedEvent
        {
            PlayerStableId = Players.Instance.Current.StableId,
            AbilityExecutionRequestedEventId = @event.Id
        });
    }

    public void HandleEvent(EntityAttackedEvent @event)
    {
        var source = GetEntityByInstanceId(@event.SourceId) as ActorNode; // TODO how would doodads be able to execute attack?
        var target = GetEntityByInstanceId(@event.TargetId);

        if (source is null || source.IsBeingDestroyed)
        {
            if (Log.DebugEnabled)
                Log.Info(nameof(Entities), $"{nameof(HandleEvent)}.{nameof(EntityAttackedEvent)}", 
                    $"Could not apply {nameof(EntityAttackedEvent)} because {nameof(source)} " +
                    $"'{@event.SourceId}' entity was null or being destroyed: '{source?.IsBeingDestroyed}'.");
            return;
        }
        
        if (target is null || target.IsBeingDestroyed)
        {
            if (Log.DebugEnabled)
                Log.Info(nameof(Entities), $"{nameof(HandleEvent)}.{nameof(EntityAttackedEvent)}", 
                    $"Could not apply {nameof(EntityAttackedEvent)} because {nameof(target)} " +
                    $"'{@event.TargetId}' entity was null or being destroyed: '{target?.IsBeingDestroyed}'.");
            return;
        }

        source.ActionEconomy.Attacked(@event.AttackType);
        target.ReceiveAttack(source, @event.AttackType, false);
    }

    public void HandleEvent(EntityPlacedResponseEvent @event)
    {
        var entity = GetEntityByInstanceId(@event.InstanceId);
        if (entity != null)
        {
            entity.CreationToken = @event.CreationToken;
            PlaceEntity(entity, false);
            return;
        }
        
        var entityBlueprint = ContentData.Instance.GetEntityBlueprintById(@event.BlueprintId);
        var player = Players.Instance.GetByStableId(@event.PlayerStableId);
        entity = InstantiateEntity(entityBlueprint, player, @event.Cost, @event.InstanceId);
        entity.ForcePlace(@event);
        
        NewPositionOccupied(entity);
    }

    public EntityNode? PlaceEntity()
    {
        if (EntityInPlacement is null)
            return null;
        
        var entity = EntityInPlacement;
        EntityInPlacement = null;
        
        _renderers.UnregisterRenderer(entity.Renderer);
        if (entity is StructureNode)
            entity.Renderer.MakeStatic();
        
        entity.DeterminePlacementValidity(true, true);
        return PlaceEntity(entity, true);
    }
    
    /// <summary>
    /// Used for initializing starting entities
    /// </summary>
    private EntityNode? PlaceEntity(Data.Entity entityBlueprint, Vector2Int mapPosition, IsometricRotation rotation)
    {
        var playerId = Players.Instance.Current;
        var entity = InstantiateEntity(entityBlueprint, playerId, []);
        entity.EntityPrimaryPosition = mapPosition;
        entity.Behaviours.AddOnBuildBehaviour(BehaviourId.Shared.StartingEntityBuildable);
        entity.DeterminePlacementValidity(false, false);
        if (entity is ActorNode actor)
            actor.SetActorRotation(rotation);
        return PlaceEntity(entity, true);
    }

    private EntityNode? PlaceEntity(EntityNode entity, bool placeAsCandidate)
    {
        var instanceId = entity.InstanceId;
        
        if (Log.DebugEnabled) 
            Log.Info(nameof(Entities), nameof(PlaceEntity), $"Placing {entity.DisplayName} " +
                                                            $"'{instanceId}' at {entity.EntityPrimaryPosition}.");

        if (TryPlaceEntity(entity, placeAsCandidate) is false)
            return null;
        
        if (placeAsCandidate)
            EntityPlaced(new EntityPlacedRequestEvent
            {
                BlueprintId = entity.BlueprintId,
                MapPosition = entity.EntityPrimaryPosition,
                Cost = entity.HasCost ? entity.CreationProgress?.TotalCost ?? [] : [],
                InstanceId = instanceId,
                ActorRotation = entity is ActorNode actor ? actor.ActorRotation : IsometricRotation.BottomRight,
                PlayerStableId = entity.Player.StableId
            });
        
        NewPositionOccupied(entity);
        
        return entity;
    }

    private static bool TryPlaceEntity(EntityNode entity, bool placeAsCandidate)
    {
        var placedSuccessfully = placeAsCandidate 
            ? entity.SetAsCandidate() 
            : entity.Place();
        
        return placedSuccessfully;
    }

    /// <summary>
    /// Creates a core entity of the game; its view is created when the registry adds it
    /// (<see cref="OnEntityAdded"/>).
    /// </summary>
    private EntityNode InstantiateEntity(Data.Entity entityBlueprint, Player player, IList<Payment> cost, 
        Guid? instanceId = null)
    {
        var core = _context.EntityRegistry.Create(entityBlueprint, player, instanceId ?? Guid.NewGuid());
        var entity = _entitiesByIds[core.InstanceId];

        entity.SetCost(cost);
        
        return entity;
    }

    private void OnEntityAdded(Core.Entity core)
    {
        EntityNode entity = core switch
        {
            Core.Structure structure => InstantiateStructure(structure),
            Core.Unit unit => InstantiateUnit(unit),
            _ => throw new ArgumentOutOfRangeException(nameof(core), core.Blueprint.Id.ToString(), 
                "No view for this entity.")
        };

        entity.RevealedUpdated += OnEntityRevealedUpdated;
        entity.Destroyed += OnEntityDestroyed;

        _entitiesByIds[entity.InstanceId] = entity;
    }

    private StructureNode InstantiateStructure(Core.Structure core)
    {
        var structure = StructureNode.InstantiateAsChild(core, _structures, _context);

        structure.Abilities.ExecutionRequested += OnAbilityExecutionRequested;

        return structure;
    }

    private UnitNode InstantiateUnit(Core.Unit core)
    {
        var unit = UnitNode.InstantiateAsChild(core, _units, _context);

        unit.FinishedMoving += OnEntityFinishedMoving;
        unit.Abilities.ExecutionRequested += OnAbilityExecutionRequested;

        return unit;
    }
    
    private void OnEntityFinishedMoving(EntityNode entity)
    {
        EntityMoving = false;
        MovementFinished(entity);
    }
    
    private void OnAbilityExecutionRequested(ActorNode sourceActor, IAbilityNode ability, IAbilityFocus focus)
    {
        AbilityExecutionRequested(new AbilityExecutionRequestedEvent
        {
            SourceActorId = sourceActor.InstanceId,
            AbilityId = ability.Id,
            Focus = focus
        });
    }

    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        _entitiesBeingDestroyed.Add(entity);
        
        if (IsEntityHovered(entity))
            HoveredEntity = null;
        
        if (entity.IsCandidate())
            OnCandidatePlacementCancelled(entity);
        
        EventBus.Instance.RaiseEntityDestroyed(entity, source, triggersOnDeathBehaviours);

        _renderers.UnregisterRenderer(entity.Renderer);

        entity.RevealedUpdated -= OnEntityRevealedUpdated;
        entity.FinishedMoving -= OnEntityFinishedMoving;
        entity.Destroyed -= OnEntityDestroyed;
        if (entity is ActorNode actor)
            actor.Abilities.ExecutionRequested -= OnAbilityExecutionRequested;

        _entitiesByIds.Remove(entity.InstanceId);
        _context.EntityRegistry.Remove(entity.Entity);
        _entitiesBeingDestroyed.Remove(entity);
    }
    
    private void OnEntityRevealedUpdated(EntityNode entity, bool isRevealed) 
        => EventBus.Instance.RaiseEntityRevealedUpdated(entity, isRevealed);
}
