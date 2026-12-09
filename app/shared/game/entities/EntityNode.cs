using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using Area = LowAgeCommon.Area;

/// <summary>
/// Selectable object that has a presence and is interactable on the map: <see cref="ActorNode"/>
/// (<see cref="StructureNode"/> or <see cref="UnitNode"/>) with abilities and stats, or a simple
/// <see cref="DoodadNode"/>.
/// </summary>
public partial class EntityNode : Node2D, INodeFromBlueprint<Data.Entity>, ITargetable
{
    [Export] public Color PlacementColorSuccess { get; set; } = Colors.Green;
    [Export] public Color PlacementColorInvalid { get; set; } = Colors.Red;

    public event Action<EntityNode> Completed = delegate { };
    public event Action<EntityNode, EntityNode?, bool> Destroyed = delegate { };
    public event Action<EntityNode> FinishedMoving = delegate { };
    public event Action<EntityNode, bool> RevealedUpdated = delegate { };
    
    public EntityId BlueprintId { get; private set; } = null!;

    /// <summary>
    /// Core state of this entity; created in <see cref="SetBlueprint"/>.
    /// </summary>
    public Core.Entity Entity { get; private set; } = null!;

    public Guid InstanceId
    {
        get => Entity?.InstanceId ?? _instanceId;
        set
        {
            _instanceId = value;
            if (Entity is not null)
                Entity.InstanceId = value;
        }
    }
    public int CreationToken { get => Entity.CreationToken; set => Entity.CreationToken = value; }

    public Player Player
    {
        get => Entity?.Player ?? _player;
        protected set => _player = value;
    }
    public EntityRenderer Renderer { get; private set; } = null!;
    public Vector2Int EntityPrimaryPosition { get => Entity.PrimaryPosition; set => Entity.PrimaryPosition = value; }
    public virtual Tiles.TileInstance EntityPrimaryTile => GetTile(EntityPrimaryPosition, false)!;
    public Vector2Int EntitySize => Entity.Size;
    public virtual Area RelativeSize => new(Vector2Int.Zero, EntitySize);
    public IList<Vector2Int> EntityOccupyingPositions => Entity.OccupyingPositions;
    public virtual IList<Tiles.TileInstance> EntityOccupyingTiles => EntityOccupyingPositions
        .Select(position => GetTile(position, false)).WhereNotNull().ToList();
    public bool ProvidesHighGround => Behaviours.GetPathfindingUpdatables().IsEmpty() is false;
    public Dictionary<Vector2Int, int> ProvidedHighGroundHeightByOccupyingPosition =>
        _providingHighGroundHeightByLocalEntityPosition.ToDictionary(pair => pair.Key + EntityPrimaryPosition, 
            pair => pair.Value);
    public string DisplayName { get; private set; } = null!;
    public string? SpriteLocation => Blueprint.Sprite;
    public bool CanBePlaced => Lifecycle.CanBePlaced;
    public bool HasCost => Lifecycle.HasCost;
    public BuildableNode? CreationProgress { get; protected set; }
    public HashSet<IAbilityNode> TargetedBy { get; } = [];
    public Behaviours Behaviours { get; protected set; } = null!;
    public bool IsBeingDestroyed => Lifecycle.IsBeingDestroyed;
    public EntityLifecycle Lifecycle => Entity.Lifecycle;
    
    /// <summary>
    /// Game this entity belongs to; set by the factory before the entity enters the tree.
    /// </summary>
    public GameContext Context { get; protected set; } = null!;
    protected IList<Tiles.TileInstance?> GetHighestTiles(IList<Vector2Int> at) => Context.Map.GetHighestTiles(at);
    protected Tiles.TileInstance? GetTile(Vector2Int at, bool isHighGround) => Context.Map.GetTile(at, isHighGround);
    protected bool Selected { get; private set; } = false;
    protected bool Hovered { get; private set; } = false;
    protected EntityLifecycleState EntityState => Lifecycle.State;

    public string CurrentStateName => EntityState.ToString();
    public IReadOnlyList<EntityModificationFlag> CurrentModificationFlags => Entity.ModificationFlags.ToList();
    
    protected IList<Tiles.TileInstance> CurrentTileDuringMovement = [];

    private Data.Entity Blueprint { get; set; } = null!;
    private Guid _instanceId = Guid.NewGuid();
    private Player _player = null!;

    private IList<Vector2> _moveGlobalPositionPath = [];
    private readonly Dictionary<Vector2Int, int> _providingHighGroundHeightByLocalEntityPosition = new();
    private float _movementDuration;
    private bool _canBePlacedOnTheWholeMap = false;
    
    public override void _Ready()
    {
        base._Ready();
        
        Renderer = GetNode<EntityRenderer>($"{nameof(EntityRenderer)}");
        Behaviours = GetNode<Behaviours>(nameof(Behaviours));
        
        _movementDuration = GetDurationFromAnimationSpeed();
        
        ClientState.Instance.WhenFlattenedChanged += OnWhenFlattenedChanged;
        EventBus.Instance.PathfindingUpdating += OnPathfindingUpdating;
        EventBus.Instance.PhaseStarted += OnPhaseStarted;
    }

    public override void _ExitTree()
    {
        ClientState.Instance.WhenFlattenedChanged -= OnWhenFlattenedChanged;
        EventBus.Instance.PathfindingUpdating -= OnPathfindingUpdating;
        EventBus.Instance.PhaseStarted -= OnPhaseStarted;
        
        base._ExitTree();
    }

    public void SetBlueprint(Data.Entity blueprint)
    {
        Blueprint = blueprint;
        Entity = CreateEntity(blueprint);
        BlueprintId = Blueprint.Id;
        DisplayName = blueprint.DisplayName;
    }

    public Vector2 GetTopCenterOffset()
    {
        const int quarterTileWidth = Constants.TileWidth / 4;
        const int halfTileWidth = Constants.TileWidth / 2;
        const int halfTileHeight = Constants.TileHeight / 2;
        
        var spriteSize = Renderer.SpriteSize;
        var offsetFromX = (RelativeSize.Size.X - 1) * new Vector2(quarterTileWidth, halfTileHeight) +
                          RelativeSize.Start.X * new Vector2(halfTileWidth, halfTileHeight);
        var offsetFromY = (RelativeSize.Size.Y - 1) * new Vector2(quarterTileWidth * -1, halfTileHeight) +
                          RelativeSize.Start.Y * new Vector2(halfTileWidth * -1, halfTileHeight);

        return new Vector2(0, spriteSize.Y * -1 - Renderer.YHighGroundOffset) + offsetFromX + offsetFromY;
    }
    
    public void SetTileHovered(bool to)
    {
        Hovered = to;
        if (Selected) 
            return;
        SetOutline(to);
        UpdateVisuals();
    }
    
    public void SetSelected(bool to)
    {
        Selected = to;
        SetOutline(to);
        UpdateVisuals();
    }

    public bool IsRevealed() => Visible;

    public virtual void SetRevealed(bool to)
    {
        Visible = to;
        RevealedUpdated(this, to);
    }

    public virtual void SetOutline(bool to) => Renderer.SetOutline(to);

    public virtual void SnapTo(Vector2 globalPosition)
    {
        GlobalPosition = globalPosition;
        Renderer.AdjustElevationOffset();
        Renderer.AdjustToRelativeSize(RelativeSize);
        Renderer.UpdateSpriteBounds();
    }

    public void SetForPlacement(bool canBePlacedOnTheWholeMap)
    {
        Lifecycle.StartPlacement();
        
        _canBePlacedOnTheWholeMap = canBePlacedOnTheWholeMap;
        Renderer.MakeDynamic();
        
        UpdateVisuals();
    }

    public bool DeterminePlacementValidity(bool requiresTargetTiles, bool requiresVision)
    {
        requiresTargetTiles = requiresTargetTiles && _canBePlacedOnTheWholeMap is false;
        var tiles = GetHighestTiles(EntityOccupyingPositions);
        Lifecycle.SetPlacementValidity(IsPlacementGenerallyValid(tiles, requiresTargetTiles, requiresVision)
                                       && Behaviours.GetBuildables().All(x => x.IsPlacementValid(tiles).IsValid));
        
        // TODO check for masks
        
        UpdateVisuals();
        return CanBePlaced;
    }
    
    public bool SetAsCandidate()
    {
        switch (Lifecycle.TryBecomeCandidate())
        {
            case EntityLifecycle.CandidateResult.NotInPlacement:
                return false;
            case EntityLifecycle.CandidateResult.InvalidPlacement:
                Destroy(null);
                return false;
        }

        UpdateVisuals();
        
        return true;
    }

    public bool IsCandidate() => Lifecycle.IsCandidate;

    public virtual void ForcePlace(EntityPlacedResponseEvent @event)
    {
        CreationToken = @event.CreationToken;
        EntityPrimaryPosition = @event.MapPosition;
        Lifecycle.ForceCandidate();

        Place();
    }

    public bool Place()
    {
        if (Lifecycle.IsReadyToBePlaced is false)
        {
            Destroy(null);
            return false;
        }
        
        Visible = Player.Equals(Players.Instance.Current);
        
        Lifecycle.MarkPlaced();
        EventBus.Instance.RaiseEntityPlaced(this);
        UpdateVisuals();
        
        if (HasCost is false)
            Complete();
        
        return true;
    }
    
    protected virtual void Complete()
    {
        Completed(this);
        Lifecycle.MarkCompleted();
        UpdateVisuals();
    }
    
    public bool IsCompleted() => Lifecycle.IsCompleted;

    public virtual void SetCost(IList<Payment> cost)
    {
        if (cost.IsEmpty() || CreationProgress is null)
        {
            Lifecycle.RemoveCost();
            CreationProgress = null;
            return;
        }
        
        CreationProgress.SetTotalCost(cost);
    }
    
    public virtual void AddModificationFlag(EntityModificationFlag flag) => Entity.AddModificationFlag(flag);

    public virtual void RemoveModificationFlag(EntityModificationFlag flag) => Entity.RemoveModificationFlag(flag);

    /// <summary>
    /// Creates the core entity; subclasses with a more specific core entity override it.
    /// </summary>
    protected virtual Core.Entity CreateEntity(Data.Entity blueprint) => new(blueprint, Player, _instanceId);

    public virtual void DropDownToLowGround()
    {
        Renderer.ResetElevationOffset();
    }
    
    public virtual float MoveUntilFinished(IList<Vector2> globalPositionPath, IList<Tiles.TileInstance> path)
    {
        var resultingTile = path.Last();
        EntityPrimaryPosition = resultingTile.Position;
        Renderer.ResetElevationOffset();
        
        globalPositionPath.Remove(globalPositionPath.First());
        _moveGlobalPositionPath = globalPositionPath;
        
        CurrentTileDuringMovement = path;
        
        MoveToNextTarget();

        return 0f;
    }

    public virtual bool CanBeMovedOnAt(Point point, Team forTeam)
    {
        if (HasHighGroundAt(point, forTeam))
            return true;

        if (point.Position.IsInBoundsOf(EntityPrimaryPosition, EntityPrimaryPosition + EntitySize))
            return false;
        
        return true;
    }

    public virtual bool CanBeMovedThroughAt(Point point, Team forTeam) => true;

    public virtual ValidationResult CanBeTargetedBy(EntityNode entity) => Player.Team.IsEnemyTo(entity.Player.Team) 
                                                                          || Config.Instance.AllowSameTeamCombat 
        ? ValidationResult.Valid 
        : ValidationResult.Invalid("Target cannot be on the same team!");
    
    public bool HasHighGroundAt(Point point, Team forTeam)
    {
        if (point.IsHighGround is false)
            return false;

        if (ProvidesHighGround is false)
            return false;

        var position = point.Position;
        
        if (position.IsInBoundsOf(EntityPrimaryPosition, EntityPrimaryPosition + EntitySize) is false)
            return false;

        var result = Behaviours.GetPathfindingUpdatables().Any(x => 
            x.CanBeMovedOnAt(position, forTeam));
        
        return result;
    }

    public bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam)
    {
        var pathfindingUpdatableBehaviours = Behaviours.GetPathfindingUpdatables();
        if (pathfindingUpdatableBehaviours.IsEmpty())
            return true;
        
        var result = pathfindingUpdatableBehaviours.All(x => 
            x.AllowsConnectionBetweenPoints(fromPoint, toPoint, forTeam));

        return result;
    }

    public virtual (int Damage, bool IsLethal) ReceiveAttack(EntityNode source, AttackType attackType, 
        bool isSimulation) => (0, false);

    protected virtual (int Damage, bool IsLethal) ReceiveDamage(EntityNode source, int amount,
        bool ignoreShields, bool isSimulation) => (0, false);
    
    /// <summary>
    /// Resolves various <see cref="DamageType"/> values into 3 main ones, see <see cref="DamageTypeResolver"/>.
    /// </summary>
    public (int Amount, DamageType Type) ResolveDamageType(int damage, DamageType type, 
        ActorNode from, bool isSimulation) => DamageTypeResolver.Resolve(damage, type,
        attackType => GetAttackDamage(from, attackType, isSimulation).Amount,
        attackType => GetAttackDamage(this, attackType, isSimulation).Amount);

    // TODO entities should also be able to receive damage, fix when this is relevant
    protected virtual (int Amount, DamageType Type) GetAttackDamage(EntityNode from, AttackType attackType, 
        bool isSimulation) => (0, DamageType.Pure);

    protected virtual int ResolveDamageArmour(int damage, DamageType damageType, bool ignoreArmour) => damage;
    
    public void Destroy(EntityNode? source, bool triggersOnDeathBehaviours = true)
    {
        if (Lifecycle.TryBeginDestroy() is false)
            return;
        
        Destroyed(this, source, triggersOnDeathBehaviours);
        QueueFree();
    }

    protected virtual void UpdateVisuals()
    {
        switch (EntityState)
        {
            case EntityLifecycleState.InPlacement:
            case EntityLifecycleState.Candidate:
                SetTint(true);
                SetTransparency(true);
                SetPlacementValidityColor(CanBePlaced);
                break;
            case EntityLifecycleState.Placed:
                SetTint(false);
                SetTransparency(true);
                break;
            case EntityLifecycleState.Completed:
                SetTransparency(false);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
        
        Renderer.SetIconVisibility(false);
    }
    
    protected virtual void UpdateSprite() // TODO fuse with UpdateVisuals?
    {
        if (Blueprint.Sprite != null)
            Renderer.SetSpriteTexture(Blueprint.Sprite);
        
        AdjustSpriteOffset();
    }

    protected void SetPlacementValidityColor(bool to) 
        => Renderer.SetTintColor(to ? PlacementColorSuccess : PlacementColorInvalid);

    protected void SetTint(bool to) => Renderer.SetTintAmount(to ? 1 : 0);

    protected void SetTransparency(bool to) => Renderer.SetAlphaAmount(to ? 0.5f : 1);

    protected void AdjustSpriteOffset(Vector2? centerOffset = null)
    {
        if (centerOffset is null)
            centerOffset = Blueprint.CenterOffset.ToGodotVector2();
        
        Renderer.UpdateSpriteOffset(EntitySize, (Vector2)centerOffset);
    }

    protected virtual void OnPhaseStarted(int turn, TurnPhase phase) { }
    
    private bool IsPlacementGenerallyValid(IList<Tiles.TileInstance?> tiles, bool requiresTargetTiles, bool requiresVision)
    {
        if (tiles.Any(tile => tile is null))
            return false;

        if (requiresVision && tiles.Any(tile => tile!.IsVisibleTo(Player)) is false)
            return false;

        if (requiresTargetTiles && tiles.All(tile => tile!.TargetType is TargetType.None))
            return false;
        
        if (tiles.Any(tile => tile!.IsOccupiedBy<UnitNode>()))
            return false;
        
        return true;
    }
    
    private void OnMovementTweenAllCompleted()
    {
        Renderer.UpdateOrigins();
        Renderer.UpdateSpriteBounds();
        
        if (CurrentTileDuringMovement.Any())
            CurrentTileDuringMovement.Remove(CurrentTileDuringMovement.First());
        
        if (_moveGlobalPositionPath.IsEmpty())
        {
            FinishedMoving(this);
            return;
        }

        MoveToNextTarget();
    }
    
    protected virtual void MoveToNextTarget()
    {
        var nextMoveTarget = _moveGlobalPositionPath.First();
        _moveGlobalPositionPath.Remove(nextMoveTarget);

        Renderer.AimSprite(nextMoveTarget);

        var tween = CreateTween();
        tween.TweenProperty(this, "global_position", nextMoveTarget, _movementDuration)
            .FromCurrent()
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.InOut);
        
        tween.TweenCallback(Callable.From(OnMovementTweenAllCompleted));
    }
    
    private static float GetDurationFromAnimationSpeed()
    {
        switch (Config.Instance.AnimationSpeed)
        {
            case Config.AnimationSpeeds.Fast:
                return 0.1f;
            case Config.AnimationSpeeds.Medium:
                return 0.25f;
            case Config.AnimationSpeeds.Slow:
                return 0.5f;
            default:
                return 0.25f;
        }
    }
    
    private void OnWhenFlattenedChanged(bool to) => UpdateVisuals();
    
    private void OnPathfindingUpdating(IPathfindingUpdatable data, bool isAdded)
    {
        if (isAdded is false || data.IsParentEntity(this) is false)
            return;

        foreach (var pair in data.FlattenedLocalPositions) 
            _providingHighGroundHeightByLocalEntityPosition[pair.Key] = pair.Value;
    }

    public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
    public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);

    public override string ToString() => $"{DisplayName} '{InstanceId}' entity at {EntityPrimaryPosition}";
}
