using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using Newtonsoft.Json;

/// <summary>
/// Parent of all entities (units, structures & doodads) and their rendering on the map.
/// </summary>
public partial class Entities : Node2D, IEntityQueries
{
    public event Action<EntityNode> MovementFinished = delegate { };
    public event Action<EntityNode> NewPositionOccupied = delegate { };
    public event Action<EntityNode> EntitySelected = delegate { };
    public event Action<EntityNode> EntityDeselected = delegate { };

    public bool EntitiesBeingDestroyed => _entitiesBeingDestroyed.Count != 0;
    public bool EntityMoving { get; private set; } = false;
    public EntityNode? SelectedEntity { get; private set; } = null;
    public EntityNode? EntityInPlacement { get; private set; } = null;
    private Core.PlacementPreview? _placement;
    public EntityNode? HoveredEntity { get; private set; } = null;
    
    private EntityRenderers _renderers = null!;
    private Node2D _units = null!;
    private Node2D _structures = null!;
    private Node2D _doodads = null!;

    private readonly Dictionary<Guid, EntityNode> _entitiesByIds = new();
    private readonly List<EntityNode> _entitiesBeingDestroyed = [];

    public override void _Ready()
    {
        _renderers = GetNode<EntityRenderers>(nameof(EntityRenderers));
        _units = GetNode<Node2D>("Units");
        _structures = GetNode<Node2D>("Structures");
        _doodads = GetNode<Node2D>("Doodads");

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
        }
        foreach (var structure in _structures.GetChildren().OfType<StructureNode>())
        {
            structure.Destroyed -= OnEntityDestroyed;
        }
        foreach (var doodad in _doodads.GetChildren().OfType<DoodadNode>())
        {
            doodad.Destroyed -= OnEntityDestroyed;
        }
        
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (EntitiesBeingDestroyed)
            return;
        
        if (Input.IsActionJustPressed(Constants.Input.Rotate)) 
            _placement?.Rotate();
        
        if (EntityMoving || EntityInPlacement != null)
            _renderers.UpdateSorting();
    }
    
    public EntityNode? GetEntityById(Guid instanceId) => GetEntityByInstanceId(instanceId);

    public EntityNode? GetEntityByInstanceId(Guid instanceId) => _entitiesByIds.ContainsKey(instanceId)
        ? _entitiesByIds[instanceId]
        : null;

    public IEnumerable<EntityNode> GetEntities() => _entitiesByIds.Values;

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

        if (CanBeHovered(HoveredEntity) is false)
        {
            HoveredEntity = null;
            return false;
        }

        return true;
    }

    public bool IsEntityHovered(EntityNode entity) => IsEntityHovered() && HoveredEntity!.Equals(entity);

    public bool TryHoveringEntity(EntityNode entity)
    {
        if (CanBeHovered(entity) is false)
            return false;

        Unhover();
        entity.SetTileHovered(true);
        HoveredEntity = entity;
        return true;
    }
    
    /// <summary>
    /// Hovers what is on the tile: its (last) occupant, or else (when wanted) the last doodad covering it, if the
    /// local player sees it.
    /// </summary>
    public bool TryHoveringEntityOn(Tiles.TileInstance tile, bool doodads)
    {
        var entity = tile.GetLastOccupantOrNull() 
                     ?? (doodads ? tile.GetEntities().LastOrDefault(candidate => candidate is DoodadNode) : null);

        if (entity?.IsRevealed() is false)
            return false;
        
        if (entity is not null && IsEntityHovered(entity))
            return true;

        Unhover();

        if (entity is not null && CanBeHovered(entity))
        {
            entity.SetTileHovered(true);
            HoveredEntity = entity;
            return true;
        }
        
        HoveredEntity = null;
        return false;
    }
    
    /// <summary>The hovered entity, if it can still be hovered, stops being hovered.</summary>
    private void Unhover()
    {
        if (IsEntityHovered())
            HoveredEntity!.SetTileHovered(false);
        HoveredEntity = null;
    }

    /// <summary>
    /// An entity being destroyed can't be hovered: its node (and its collider, found under the cursor) stays until the
    /// end of the frame, and is freed then.
    /// </summary>
    private static bool CanBeHovered(EntityNode entity) => IsInstanceValid(entity)
                                                           && entity.IsQueuedForDeletion() is false
                                                           && entity.IsBeingDestroyed is false;

    /// <summary>
    /// The top actor whose sprite is under the cursor. Doodads are left to their tiles
    /// (<see cref="TryHoveringEntityOn"/>), so an actor drawn over a doodad comes first.
    /// </summary>
    public EntityNode? GetTopEntity(Vector2 globalPosition)
    {
        var topZ = float.NegativeInfinity;
        EntityNode? topEntity = null;

        var colliders = Colliders.GetAt(globalPosition, GetWorld2D());
        
        foreach (var collider in colliders)
        {
            if ((collider.GetParent().GetParent() is EntityNode entity) is false || entity is DoodadNode 
                || CanBeHovered(entity) is false)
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
    
    public void MoveEntity(EntityNode entity, IList<Vector2> globalPath, IList<Tiles.TileInstance> path)
    {
        EntityMoving = true;
        entity.MoveUntilFinished(globalPath, path);
    }
    
    public void RegisterRenderer(EntityNode entity)
    {
        _renderers.RegisterRenderer(entity.Renderer);
        _renderers.UpdateSorting();
    }

    /// <summary>Starts placing an entity to build with the ability (see <see cref="Core.LocalPlayer.BeginPlacement"/>).</summary>
    public EntityNode SetEntityForPlacement(BuildNode buildAbility, EntityId entityId)
    {
        _placement = _context.Game.LocalPlayer!.BeginPlacement((Core.Build)buildAbility.Ability, entityId);
        var newEntity = _placement.Entity.ToNode();
        
        newEntity.ShowInPlacement();
        EntityInPlacement = newEntity;
        
        _renderers.RegisterRenderer(EntityInPlacement.Renderer);
        
        return newEntity;
    }

    public void UpdateEntityInPlacement(Vector2Int mapPosition, Vector2 globalPosition)
    {
        if (EntityInPlacement is null)
            return;
        
        _placement!.MoveTo(mapPosition);
        EntityInPlacement.SnapTo(globalPosition);
        EntityInPlacement.ShowPlacementValidity();
    }

    public void CancelPlacement()
    {
        if (_placement is not null)
            _context.Game.LocalPlayer!.CancelPlacement(_placement);
        _placement = null;
        EntityInPlacement = null;
    }

    /// <summary>The player cancelled their candidate in the UI.</summary>
    public void OnCandidatePlacementCancelled(EntityNode entity) => _context.Game.LocalPlayer!.CancelCandidate(entity.Entity);

    /// <summary>
    /// A player lost (the core destroyed their entities): everyone else's entities are revealed.
    /// </summary>
    public void RevealOtherPlayersEntities(Player player)
    {
        foreach (var entity in _entitiesByIds.Values.ToList())
        {
            if (entity.Player.Equals(player) is false)
                entity.SetRevealed(true); // TODO see ClientMap handling of GameLostEvent
        }
    }

    /// <summary>
    /// The core made an entity a candidate where it stands: shows it so.
    /// </summary>
    public void ShowCandidate(EntityNode entity)
    {
        if (ReferenceEquals(entity, EntityInPlacement))
        {
            EntityInPlacement = null;
            _renderers.UnregisterRenderer(entity.Renderer);
            if (entity is StructureNode)
                entity.Renderer.MakeStatic();
        }
        
        entity.ShowAsCandidate();
        _renderers.UpdateSorting(entity);
    }

    /// <summary>
    /// The core placed an entity the server confirmed: shows it where it stands.
    /// </summary>
    public void ShowPlaced(Core.Entity core, bool shown)
    {
        if (shown)
            NewPositionOccupied(core.ToNode());
    }

    /// <summary>
    /// Builds the entity being placed where it stands (see <see cref="Core.LocalPlayer.ConfirmPlacement"/>); it stays
    /// in placement when the build could not be activated.
    /// </summary>
    public ValidationResult ConfirmPlacement()
    {
        if (_placement is null)
            return ValidationResult.Invalid("Placement was not successful.");

        if (Log.DebugEnabled) 
            Log.Info(nameof(Entities), nameof(ConfirmPlacement), $"Placing {EntityInPlacement?.DisplayName} " +
                                                               $"'{_placement.Entity.InstanceId}' at " +
                                                               $"{_placement.Entity.PrimaryPosition}.");

        var result = _context.Game.LocalPlayer!.ConfirmPlacement(_placement);
        if (result.IsValid)
            _placement = null;
        return result;
    }

    /// <summary>
    /// Creates a core entity of the game; its view is created when the registry adds it
    /// (<see cref="OnEntityAdded"/>).
    /// </summary>
    private EntityNode InstantiateEntity(Data.Entity entityBlueprint, Player player, IList<Payment> cost, 
        Guid? instanceId = null)
    {
        var core = _context.Game.CreateEntity(entityBlueprint, player, instanceId ?? Guid.NewGuid(), cost);
        return _entitiesByIds[core.InstanceId];
    }

    private void OnEntityAdded(Core.Entity core)
    {
        EntityNode entity = core switch
        {
            Core.Structure structure => InstantiateStructure(structure),
            Core.Unit unit => InstantiateUnit(unit),
            Core.Doodad doodad => DoodadNode.InstantiateAsChild(doodad, _doodads, _context),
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

        return structure;
    }

    private UnitNode InstantiateUnit(Core.Unit core)
    {
        var unit = UnitNode.InstantiateAsChild(core, _units, _context);

        unit.FinishedMoving += OnEntityFinishedMoving;

        return unit;
    }
    
    private void OnEntityFinishedMoving(EntityNode entity)
    {
        EntityMoving = false;
        MovementFinished(entity);
    }
    
    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        _entitiesBeingDestroyed.Add(entity);
        
        if (IsEntityHovered(entity))
            HoveredEntity = null;
        
        

        _renderers.UnregisterRenderer(entity.Renderer);

        entity.RevealedUpdated -= OnEntityRevealedUpdated;
        entity.FinishedMoving -= OnEntityFinishedMoving;
        entity.Destroyed -= OnEntityDestroyed;

        _entitiesByIds.Remove(entity.InstanceId);
        _entitiesBeingDestroyed.Remove(entity);
    }
    
    private void OnEntityRevealedUpdated(EntityNode entity, bool isRevealed) 
        => ClientState.Instance.RaiseEntityRevealedUpdated(entity, isRevealed);
}
