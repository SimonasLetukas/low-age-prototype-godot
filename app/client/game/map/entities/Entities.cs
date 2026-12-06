using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeData.Domain.Entities;
using LowAgeData.Domain.Entities.Actors.Structures;
using LowAgeData.Domain.Entities.Actors.Units;
using LowAgeData.Domain.Factions;
using LowAgeCommon;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Modifications;
using LowAgeData.Domain.Common.Shape;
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
    private PlayerPriority _playerPriority = null!;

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
    public void SetContext(GameContext context) => _context = context;
    
    public void Initialize()
    {
        _playerPriority = new PlayerPriority
        {
            Queue = Players.Instance.GetAll().OrderBy(x => x.StableId).ToList(),
        };
        
    }

    public override void _ExitTree()
    {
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

        var data = Data.Instance;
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
        Entity blueprint,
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
        var deterministicInitiative = Config.Instance.DeterministicInitiative;
        var actorsGroupedBySortedInitiative = GetActorInitiativeMap()
            .OrderByDescending(pair => deterministicInitiative ? (int)pair.Value : pair.Value)
            .ThenBy(pair => pair.Key.CreationToken)
            .GroupBy(pair => deterministicInitiative ? (int)pair.Value : pair.Value)
            .Select(group => group.Select(pair => pair.Key));

        var finalOrder = ResolveIdenticalInitiatives(actorsGroupedBySortedInitiative);
        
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
        var newEntityBlueprint = Data.Instance.GetEntityBlueprintById(entityId);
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
        
        var entityBlueprint = Data.Instance.GetEntityBlueprintById(@event.BlueprintId);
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
    private EntityNode? PlaceEntity(Entity entityBlueprint, Vector2Int mapPosition, IsometricRotation rotation)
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

    private EntityNode InstantiateEntity(Entity entityBlueprint, Player player, IList<Payment> cost, 
        Guid? instanceId = null)
    {
        EntityNode entity = entityBlueprint switch
        {
            Structure structure => InstantiateStructure(structure, player),
            Unit unit => InstantiateUnit(unit, player),
            _ => throw new ArgumentOutOfRangeException($"No possible cast for entity '{entityBlueprint.Id}'")
        };

        entity.RevealedUpdated += OnEntityRevealedUpdated;
        entity.Destroyed += OnEntityDestroyed;

        if (instanceId != null)
            entity.InstanceId = (Guid)instanceId;
        _entitiesByIds[entity.InstanceId] = entity;

        entity.SetCost(cost);
        
        return entity;
    }

    private StructureNode InstantiateStructure(Structure structureBlueprint, Player player)
    {
        var structure = StructureNode.InstantiateAsChild(structureBlueprint, _structures, player, _context);

        structure.Abilities.ExecutionRequested += OnAbilityExecutionRequested;

        return structure;
    }

    private UnitNode InstantiateUnit(Unit unitBlueprint, Player player)
    {
        var unit = UnitNode.InstantiateAsChild(unitBlueprint, _units, player, _context);

        unit.FinishedMoving += OnEntityFinishedMoving;
        unit.Abilities.ExecutionRequested += OnAbilityExecutionRequested;

        return unit;
    }
    
    private Dictionary<ActorNode, float> GetActorInitiativeMap()
    {
        var deterministicInitiative = Config.Instance.DeterministicInitiative;
        var entityInitiativeMap = new Dictionary<ActorNode, float>();
        
        foreach (var entity in _entitiesByIds.Values.OrderBy(e => e.CreationToken))
        {
            if (_entitiesBeingDestroyed.Contains(entity))
                continue;
            
            if (entity is not ActorNode actor 
                || actor.HasInitiative is false 
                || actor.IsCompleted() is false
                || actor.WorkingOn.Any(ability => ability.ConsumesAction 
                                                  && ability.Timing.Equals(TurnPhase.Planning)))
                continue;

            var initiativeBonus = (actor.Initiative!.MaxAmount - actor.Initiative!.CurrentAmount) / 1.5f;

            var initiative = deterministicInitiative 
                ? actor.Initiative!.MaxAmount 
                : Mathf.Max((float)Dice.RollMultiple(19, actor.Initiative!.MaxAmount).Sum() / 10 
                            + initiativeBonus, 0);

            actor.Initiative.Apply(Change.SetCurrent, initiative);
            
            if (Log.DebugEnabled)
                Log.Info(nameof(Entities), nameof(GetActorInitiativeMap), 
                    $"{actor} {nameof(initiative)} {initiative}. {nameof(actor.WorkingOn)}: " +
                         $"{string.Join(", ", actor.WorkingOn.Select(w => w.Ability.DisplayName))}");
            
            entityInitiativeMap[actor] = initiative;
        }
        
        return entityInitiativeMap;
    }

    private List<ActorNode> ResolveIdenticalInitiatives(
        IEnumerable<IEnumerable<ActorNode>> entitiesGroupedBySortedInitiative)
    {
        var finalOrder = new List<ActorNode>();

        foreach (var group in entitiesGroupedBySortedInitiative)
        {
            var entitiesByPlayer = new Dictionary<Player, List<ActorNode>>();
            foreach (var entity in group)
            {
                if (entitiesByPlayer.ContainsKey(entity.Player) is false)
                    entitiesByPlayer[entity.Player] = [];
                
                entitiesByPlayer[entity.Player].Add(entity);
            }

            while (entitiesByPlayer.Values.Any(entities => entities.Count > 0))
            {
                var uniquePlayerEntityGroup = new List<ActorNode>();
                foreach (var player in entitiesByPlayer.Keys
                             .Where(player => entitiesByPlayer[player].Count > 0)
                             .OrderBy(player => player.StableId))
                {
                    uniquePlayerEntityGroup.Add(entitiesByPlayer[player].First());
                    entitiesByPlayer[player].RemoveAt(0);
                }

                uniquePlayerEntityGroup.Sort((entityA, entityB) => 
                    _playerPriority.Compare(entityA.Player, entityB.Player));
                _playerPriority.Rotate();
                
                finalOrder.AddRange(uniquePlayerEntityGroup);
            }
        }

        return finalOrder;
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
        _entitiesBeingDestroyed.Remove(entity);
    }
    
    private void OnEntityRevealedUpdated(EntityNode entity, bool isRevealed) 
        => EventBus.Instance.RaiseEntityRevealedUpdated(entity, isRevealed);

    private class PlayerPriority
    {
        public required IList<Player> Queue { private get; init; }

        public int Compare(Player p1, Player p2) => Queue.IndexOf(p1).CompareTo(Queue.IndexOf(p2));

        public void Rotate()
        {
            if (Queue.Count < 1)
                return;
            
            var firstPlayer = Queue.First();
            Queue.RemoveAt(0);
            Queue.Add(firstPlayer);
        }
    }
}
