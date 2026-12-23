using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using LowAgeVisualData;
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

    public event Action<EntityNode, EntityNode?, bool> Destroyed = delegate { };
    public event Action<EntityNode> FinishedMoving = delegate { };
    public event Action<EntityNode, bool> RevealedUpdated = delegate { };
    
    public EntityId BlueprintId { get; private set; } = null!;

    /// <summary>
    /// Core state of this entity (created by the core <see cref="EntityRegistry"/>; the node is its view).
    /// </summary>
    public Core.Entity Entity { get; protected set; } = null!;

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
    public bool ProvidesHighGround => Entity.ProvidesHighGround;
    public Dictionary<Vector2Int, int> ProvidedHighGroundHeightByOccupyingPosition =>
        _providingHighGroundHeightByLocalEntityPosition.ToDictionary(pair => pair.Key + EntityPrimaryPosition, 
            pair => pair.Value);
    public string DisplayName { get; private set; } = null!;
    public string Description { get; private set; } = string.Empty;
    public string? SpriteLocation => Visual.Look.Image;
    public bool CanBePlaced => Lifecycle.CanBePlaced;
    public bool HasCost => Lifecycle.HasCost;
    /// <summary>The view of the core entity's build progress (none once completed or without a cost).</summary>
    public BuildableNode? CreationProgress => Entity.CreationProgress is { } progress 
        ? Behaviours.ViewOf(progress) as BuildableNode 
        : null;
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
    
    protected EntityVisual Visual { get; private set; } = null!;

    protected IList<Tiles.TileInstance> CurrentTileDuringMovement = [];

    private Data.Entity Blueprint { get; set; } = null!;
    private Guid _instanceId = Guid.NewGuid();
    private Player _player = null!;

    private IList<Vector2> _moveGlobalPositionPath = [];
    private readonly Dictionary<Vector2Int, int> _providingHighGroundHeightByLocalEntityPosition = new();
    private float _movementDuration;
    
    private GameMap? _gameMap;
    private EntityPatch? _patch;
    private Mark? _mark;

    public override void _Ready()
    {
        base._Ready();
        
        Renderer = GetNode<EntityRenderer>($"{nameof(EntityRenderer)}");
        Behaviours = GetNode<Behaviours>(nameof(Behaviours));
        
        _movementDuration = Config.Instance.AnimationStepSeconds;
        
        ClientState.Instance.WhenFlattenedChanged += OnWhenFlattenedChanged;
        _gameMap = Context.Map.GameMap;
        _gameMap.HighGroundUpdated += OnHighGroundUpdated;
    }

    public override void _ExitTree()
    {
        ClientState.Instance.WhenFlattenedChanged -= OnWhenFlattenedChanged;
        if (_gameMap is not null)
            _gameMap.HighGroundUpdated -= OnHighGroundUpdated;
        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        if (Entity is not null)
        {
            Entity.Destroyed -= OnEntityDestroyed;
            Entity.Completed -= OnEntityCompleted;
            Entity.Placing -= OnEntityPlacing;
            Entity.Placed -= OnEntityPlaced;
        }

        base._ExitTree();
    }

    public void SetBlueprint(Data.Entity blueprint)
    {
        Blueprint = blueprint;
        Visual = VisualData.Instance.Of(blueprint.Id);
        CoreViews.Register(Entity, this);
        Entity.Destroyed += OnEntityDestroyed;
        Entity.Completed += OnEntityCompleted;
        Entity.Placing += OnEntityPlacing;
        Entity.Placed += OnEntityPlaced;
        Behaviours.Initialize(Entity);
        BlueprintId = Blueprint.Id;
        DisplayName = blueprint.DisplayName;
        Description = blueprint.Description;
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

    /// <summary>
    /// Pulses its outline while hovered or selected; an entity drawn as a patch shows one around the patch only then.
    /// </summary>
    public virtual void SetOutline(bool to)
    {
        if (_patch is null)
        {
            Renderer.SetOutline(to);
            return;
        }

        _patch.SetOutline(to ? new Color(Players.Instance.IsCurrentPlayerAllyTo(Player)
            ? Constants.Palette.Highlight.Green
            : Constants.Palette.Highlight.Red) : null);
    }

    /// <summary>Puts it where it is now, drawn in its current size.</summary>
    public virtual void SnapTo(Vector2 globalPosition)
    {
        GlobalPosition = globalPosition;
        if (_patch is not null)
        {
            _patch.Show(new Area(Entity.PrimaryPosition, EntitySize));
            return;
        }

        Renderer.AdjustElevationOffset();
        Renderer.AdjustToRelativeSize(RelativeSize);
        Renderer.UpdateSpriteBounds();
    }

    /// <summary>The core entity is being placed (it follows the cursor).</summary>
    public void ShowInPlacement()
    {
        Renderer.MakeDynamic();
        
        UpdateVisuals();
    }

    /// <summary>Shows whether the entity in placement can be placed where it stands.</summary>
    public void ShowPlacementValidity() => UpdateVisuals();

    
    /// <summary>The core entity became a candidate.</summary>
    public void ShowAsCandidate() => UpdateVisuals();

    public bool IsCandidate() => Lifecycle.IsCandidate;

    /// <summary>The core entity is about to be placed: shown to its own player.</summary>
    private void OnEntityPlacing(Core.Entity entity) => Visible = Player.Equals(Context.Session.Perspective);

    private void OnEntityPlaced(Core.Entity entity) => UpdateVisuals();
    
    /// <summary>
    /// The core entity completed: shows it.
    /// </summary>
    protected virtual void OnEntityCompleted(Core.Entity entity) => UpdateVisuals();
    
    public bool IsCompleted() => Lifecycle.IsCompleted;

    

    /// <summary>
    /// Creates the core entity; subclasses with a more specific core entity override it.
    /// </summary>

    public virtual void DropDownToLowGround()
    {
        Renderer.ResetElevationOffset();
    }
    
    /// <summary>
    /// Animates a move along the path (the core entity already moved).
    /// </summary>
    public virtual void MoveUntilFinished(IList<Vector2> globalPositionPath, IList<Tiles.TileInstance> path)
    {
        Renderer.ResetElevationOffset();
        
        globalPositionPath.Remove(globalPositionPath.First());
        _moveGlobalPositionPath = globalPositionPath;
        
        CurrentTileDuringMovement = path;
        
        MoveToNextTarget();
    }

    /// <inheritdoc cref="Core.Entity.CanBeMovedOnAt"/>
    public bool CanBeMovedOnAt(Point point, Team forTeam) => Entity.CanBeMovedOnAt(point, forTeam);

    /// <inheritdoc cref="Core.Entity.CanBeMovedThroughAt"/>
    public bool CanBeMovedThroughAt(Point point, Team forTeam) => Entity.CanBeMovedThroughAt(point, forTeam);

    /// <inheritdoc cref="Core.Entity.CanBeTargetedBy"/>
    public ValidationResult CanBeTargetedBy(EntityNode source) 
        => Entity.CanBeTargetedBy(source.Entity, Context.Game.Options.AllowSameTeamCombat);

    public bool HasHighGroundAt(Point point, Team forTeam) => Entity.HasHighGroundAt(point, forTeam);

    /// <inheritdoc cref="Core.Entity.AllowsConnectionBetweenPoints"/>
    public bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam) 
        => Entity.AllowsConnectionBetweenPoints(fromPoint, toPoint, forTeam);

    /// <summary>
    /// An attack from the source on this entity, received by what it stands for (<see cref="Core.Entity.AimedAt"/>;
    /// only actors attack and receive attacks), see <see cref="Core.Actor.ReceiveAttack"/>.
    /// </summary>
    public (int Damage, bool IsLethal) ReceiveAttack(EntityNode source, AttackType attackType, bool isSimulation) 
        => Entity.AimedAt is Core.Actor target && source.Entity is Core.Actor attacker
            ? target.ReceiveAttack(attacker, attackType, isSimulation)
            : (0, false);
    
    public void Destroy(EntityNode? source, bool triggersOnDeathBehaviours = true) 
        => Entity.Destroy(source?.Entity, triggersOnDeathBehaviours);

    private void OnEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours)
    {
        Destroyed(this, source?.ToNode(), triggersOnDeathBehaviours);
        _patch?.Disappear(GetParent());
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
                ShowMarkTint();
                SetTransparency(true);
                break;
            case EntityLifecycleState.Completed:
                ShowMarkTint();
                SetTransparency(false);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
        
        Renderer.SetIconVisibility(false);
    }
    
    protected virtual void UpdateSprite() => Show(Visual.Look); // TODO fuse with UpdateVisuals?

    protected void Show(Look look, bool isAnchorFlipped = false)
    {
        switch (look)
        {
            case Patch patch:
                Renderer.Visible = false;
                _patch ??= EntityPatch.InstantiateAsChild(patch, this, () => Context.Session.LoadingSavedGame);
                break;
            case Sprite sprite:
                Renderer.SetSpriteTexture(sprite.Image);
                var anchor = sprite.Anchor.ToGodotVector2();
                Renderer.UpdateSpriteOffset(EntitySize, isAnchorFlipped 
                    ? new Vector2(Renderer.SpriteSize.X - anchor.X, anchor.Y) 
                    : anchor);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(look), look, "An entity can't be drawn with this look.");
        }
    }

    /// <summary>
    /// Shows the mark of a behaviour on it (none: no mark): its overlay at once, its tint whenever the entity isn't
    /// being placed (placement shows its own colours).
    /// </summary>
    public void ShowMark(Mark? mark)
    {
        if (Equals(_mark, mark))
            return;

        _mark = mark;
        if (mark?.Overlay is { } overlay)
            Renderer.ShowOverlay(overlay.Sprite.Image, overlay.Sprite.Anchor.ToGodotVector2(), overlay.Below);
        else
            Renderer.HideOverlay();

        if (EntityState is EntityLifecycleState.Placed or EntityLifecycleState.Completed)
            ShowMarkTint();
    }

    private void ShowMarkTint()
    {
        if (_mark?.Tint is not { } tint)
        {
            SetTint(false);
            return;
        }

        Renderer.SetTintColor(Color.FromHtml(tint.Colour));
        Renderer.SetTintAmount(tint.Strength);
    }

    protected void SetPlacementValidityColor(bool to) 
        => Renderer.SetTintColor(to ? PlacementColorSuccess : PlacementColorInvalid);

    protected void SetTint(bool to) => Renderer.SetTintAmount(to ? 1 : 0);

    protected void SetTransparency(bool to) => Renderer.SetAlphaAmount(to ? 0.5f : 1);

    protected virtual void OnPhaseStarted(int turn, TurnPhase phase) { }
    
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
    
    private void OnWhenFlattenedChanged(bool to) => UpdateVisuals();
    
    private void OnHighGroundUpdated(HighGroundProvider provider, bool isAdded)
    {
        if (isAdded is false || provider.Owner.Equals(Entity) is false)
            return;

        foreach (var (position, level) in provider.LevelByLocalPosition) 
            _providingHighGroundHeightByLocalEntityPosition[position] = 
                VisualData.Instance.GetHighGroundHeight(provider.Blueprint.Id, level);
    }

    public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
    public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);

    public override string ToString() => $"{DisplayName} '{InstanceId}' entity at {EntityPrimaryPosition}";
}
