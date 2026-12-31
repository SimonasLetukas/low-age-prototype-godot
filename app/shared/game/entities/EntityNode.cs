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
    /// <summary>Shown moving, it starts a step off a tile of its path.</summary>
    public event Action<EntityNode> StepStarted = delegate { };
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
    public string? SpriteLocation => FrontLook.Image;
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

    /// <summary>The look it has from its front side: the one a behaviour gives it, otherwise its own.</summary>
    protected Look FrontLook => _behaviourLook?.Front ?? OwnLook;

    /// <summary>The look it has from its back side: the one a behaviour gives it, otherwise its own.</summary>
    protected Look BackLook => _behaviourLook?.Back ?? Visual.BackSide ?? OwnLook;

    /// <summary>Its own look; one drawn as its creator (<see cref="LowAgeVisualData.Likeness"/>) has that sprite once it
    /// took it.</summary>
    protected virtual Look OwnLook => Visual.Look;

    /// <summary>The sprite it is drawn with now; none for a patch.</summary>
    public Sprite? ShownSprite { get; private set; }

    /// <summary>Its health and shields, shown while it is outlined (nothing for an entity that can't be hurt).</summary>
    public VitalsBars VitalsBars { get; private set; } = null!;

    /// <summary>Whether it has stats of its own to show: an actor, or a doodad standing in as one.</summary>
    public bool CanBeHurt => Entity.Vitals is not null;

    private (Look Front, Look Back)? _behaviourLook;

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
    private bool _snapped;
    private bool _goesOnceMoved;
    private bool _appearanceHeld;
    private bool _wasVisibilityRestricted;

    public override void _Ready()
    {
        base._Ready();
        
        VitalsBars = GetNode<VitalsBars>(nameof(VitalsBars));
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
            Entity.ModificationFlagsChanged -= OnModificationFlagsChanged;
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
        Entity.ModificationFlagsChanged += OnModificationFlagsChanged;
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
        var cling = Renderer.ClingOffset;
        const int quarterTileWidth = Constants.TileWidth / 4;
        const int halfTileWidth = Constants.TileWidth / 2;
        const int halfTileHeight = Constants.TileHeight / 2;
        
        var spriteSize = Renderer.SpriteSize;
        var offsetFromX = (RelativeSize.Size.X - 1) * new Vector2(quarterTileWidth, halfTileHeight) +
                          RelativeSize.Start.X * new Vector2(halfTileWidth, halfTileHeight);
        var offsetFromY = (RelativeSize.Size.Y - 1) * new Vector2(quarterTileWidth * -1, halfTileHeight) +
                          RelativeSize.Start.Y * new Vector2(halfTileWidth * -1, halfTileHeight);

        return new Vector2(0, spriteSize.Y * -1 - Renderer.YHighGroundOffset) + offsetFromX + offsetFromY + cling;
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

    /// <summary>
    /// The actor that created it, when an arrow goes from that actor to it (<see cref="EntityVisual.ArrowFromCreator"/>).
    /// </summary>
    public Core.Entity? ArrowFrom => Visual.ArrowFromCreator ? Entity.CreatedBy?.ClosestActorOrNull : null;

    public bool IsRevealed() => Visible;

    /// <summary>
    /// A tile it stands on is seen by the local player now, or not: it is shown as <see cref="IsRevealedWhen"/> says,
    /// unless its flags decide who sees it (<see cref="Core.Entity.IsVisibilityRestricted"/>; the core judges them).
    /// Hidden, it isn't shown anew while it leaves the game (its flags gone by then).
    /// </summary>
    public void SetRevealed(bool to)
    {
        if (IsBeingDestroyed && Visible is false)
            return;

        var isRevealed = Entity.IsVisibilityRestricted
            ? Context.Game.Vision.IsVisibleTo(Entity, Players.Instance.Current)
            : IsRevealedWhen(to);
        Visible = isRevealed;
        RevealedUpdated(this, isRevealed);
    }

    /// <summary>Whether it is shown when one of its tiles is seen, or none is.</summary>
    protected virtual bool IsRevealedWhen(bool isTileSeen) => isTileSeen;

    private void OnModificationFlagsChanged()
    {
        if (Entity.IsVisibilityRestricted)
            UpdateRevealed();
        else if (_wasVisibilityRestricted)
            Callable.From(UpdateRevealed).CallDeferred(); // It may leave right after its flags (with the buff giving them)

        _wasVisibilityRestricted = Entity.IsVisibilityRestricted;
    }

    private void UpdateRevealed()
    {
        if (IsInstanceValid(this) && IsBeingDestroyed is false)
            SetRevealed(Context.Game.Vision.IsVisibleTo(Entity, Players.Instance.Current));
    }

    /// <summary>
    /// Pulses its outline while hovered or selected; an entity drawn as a patch shows one around the patch only then.
    /// </summary>
    public virtual void SetOutline(bool to)
    {
        VitalsBars.SetOutlined(to);
        if (_patch is null)
        {
            Renderer.SetOutline(to);
            return;
        }

        _patch.SetOutline(to ? new Color(Players.Instance.IsCurrentPlayerAllyTo(Player)
            ? Constants.Palette.Highlight.Green
            : Constants.Palette.Highlight.Red) : null);
    }

    /// <summary>Whether it is drawn as a sprite (rather than a patch on the tiles it covers, see <see cref="Patch"/>).</summary>
    public bool IsSprite => Visual.Look is Sprite or Likeness;

    /// <summary>Whether a move of it is being animated (<see cref="MoveUntilFinished"/>).</summary>
    public bool IsShownMoving { get; private set; }

    /// <summary>Whether it has appeared on the map (see <see cref="SnapTo"/>).</summary>
    public bool HasAppeared { get; private set; }

    /// <summary>
    /// Puts it where it is now, drawn in its current size; the first time, it appears (by its look's transition), unless
    /// its appearance is held (<see cref="HoldAppearance"/>).
    /// </summary>
    public virtual void SnapTo(Vector2 globalPosition)
    {
        GlobalPosition = globalPosition;
        _snapped = true;
        if (_patch is not null)
        {
            if (HasAppeared)
                ShowPatch();
            else if (_appearanceHeld is false)
                Appear();
            return;
        }

        Renderer.AdjustElevationOffset();
        Renderer.AdjustToRelativeSize(RelativeSize);
        Renderer.UpdateSpriteBounds();
        if (HasAppeared is false && _appearanceHeld is false)
            Appear();
    }

    /// <summary>It doesn't appear until released (<see cref="ReleaseAppearance"/>); it isn't shown meanwhile.</summary>
    public void HoldAppearance()
    {
        if (HasAppeared)
            return;

        _appearanceHeld = true;
        if (_patch is null)
            Renderer.HideUntilAppearing();
    }

    /// <summary>Its patch is on the tiles it covers, or on those its search looks on (<see cref="Patch.Search"/>).</summary>
    private void ShowPatch() => _patch!.Show(new Area(Entity.PrimaryPosition, EntitySize),
        Visual.Look is Patch { Search: { } search } ? Context.Game.Areas.OfSearchBy(Entity, search) : null);

    /// <summary>It appears, if it was held and has been put on the map already.</summary>
    public void ReleaseAppearance()
    {
        if (_appearanceHeld is false)
            return;

        _appearanceHeld = false;
        if (_snapped)
            Appear();
    }

    private void Appear()
    {
        HasAppeared = true;
        if (_patch is not null)
        {
            ShowPatch();
            return;
        }

        Renderer.Appear((OwnLook as Sprite)?.Appear, Context.Session.LoadingSavedGame);
    }

    /// <summary>
    /// Whether it is shown moving and has yet to leave the position on its way: its footprint covers it at a step after
    /// the one it is making (the end of its path excluded).
    /// </summary>
    public bool IsStillToLeave(Vector2Int position, bool isOnHighGround) 
        => IsShownMoving && CurrentTileDuringMovement.Skip(1).SkipLast(1)
            .Any(tile => Covers(tile, position, isOnHighGround));

    private bool Covers(Tiles.TileInstance at, Vector2Int position, bool isOnHighGround)
        => at.Tile.IsHighGroundTile == isOnHighGround
           && position.X >= at.Position.X && position.X < at.Position.X + EntitySize.X
           && position.Y >= at.Position.Y && position.Y < at.Position.Y + EntitySize.Y;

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
    /// Animates a move along the path (the core entity already moved). A move shown while one is still shown continues
    /// it (a move made in parts, see <see cref="Core.Movement.Apply"/>): the path starts where the one before ends.
    /// While a save loads nothing is animated: it waits at the end of its path until everything has loaded
    /// (<see cref="FinishMove"/>).
    /// </summary>
    public virtual void MoveUntilFinished(IList<Vector2> globalPositionPath, IList<Tiles.TileInstance> path)
    {
        if (Context.Session.LoadingSavedGame)
        {
            IsShownMoving = true;
            Renderer.ResetElevationOffset();
            if (globalPositionPath.Count > 1)
                GlobalPosition = globalPositionPath[^2];
            Renderer.AimSprite(globalPositionPath[^1]);
            GlobalPosition = globalPositionPath[^1];
            _moveGlobalPositionPath = [];
            CurrentTileDuringMovement = [path[^1]];
            return;
        }

        if (IsShownMoving)
        {
            _moveGlobalPositionPath = _moveGlobalPositionPath.Concat(globalPositionPath.Skip(1)).ToList();
            CurrentTileDuringMovement = CurrentTileDuringMovement.Concat(path.Skip(1)).ToList();
            return;
        }

        IsShownMoving = true;
        Renderer.ResetElevationOffset();
        
        globalPositionPath.Remove(globalPositionPath.First());
        _moveGlobalPositionPath = globalPositionPath;
        
        CurrentTileDuringMovement = path;
        
        MoveToNextTarget();
    }

    /// <summary>Its moves made while a save loaded end: it stands where they led.</summary>
    public virtual void FinishMove()
    {
        if (IsShownMoving is false)
            return;

        Renderer.UpdateOrigins();
        Renderer.UpdateSpriteBounds();
        CurrentTileDuringMovement = [];
        IsShownMoving = false;
        FinishedMoving(this);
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
    /// only actors attack and receive attacks), see <see cref="Core.Vitals.ReceiveAttack"/>.
    /// </summary>
    public (int Damage, bool IsLethal) ReceiveAttack(EntityNode source, AttackType attackType, bool isSimulation) 
        => Entity.AimedAt.Vitals is { } target && source.Entity is Core.Actor attacker
            ? target.ReceiveAttack(attacker, attackType, isSimulation)
            : (0, false);

    /// <summary>
    /// The preview of an attack from the source on this entity, on each actor it would hurt (what it stands for, then
    /// those sharing its damage), see <see cref="Core.Vitals.PreviewAttack"/>.
    /// </summary>
    public IReadOnlyList<(EntityNode Entity, int Damage, bool IsLethal)> PreviewAttack(EntityNode source,
        AttackType attackType)
        => Entity.AimedAt.Vitals is { } target && source.Entity is Core.Actor attacker
            ? target.PreviewAttack(attacker, attackType)
                .Select(preview => (preview.Entity.ToNode(), preview.Damage, preview.IsLethal)).ToList()
            : [];
    
    public void Destroy(EntityNode? source, bool triggersOnDeathBehaviours = true) 
        => Entity.Destroy(source?.Entity, triggersOnDeathBehaviours);

    /// <summary>
    /// The core entity is gone: its view goes too, once shown where it went (a unit destroyed on its move, e.g. by the
    /// doodads it entered, finishes the move it is shown making first: the core stopped it where it was destroyed).
    /// </summary>
    private void OnEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours)
    {
        Destroyed(this, source?.ToNode(), triggersOnDeathBehaviours);
        _patch?.Disappear(GetParent());
        if (IsShownMoving && Context.Session.LoadingSavedGame is false)
        {
            _goesOnceMoved = true;
            return;
        }

        Go();
    }

    private void Go()
    {
        if (_patch is null && HasAppeared && IsVisibleInTree() && Context.Session.LoadingSavedGame is false)
            Renderer.Disappear((OwnLook as Sprite)?.Disappear, GetParent());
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
    
    protected virtual void UpdateSprite() => Show(FrontLook); // TODO fuse with UpdateVisuals?

    /// <summary>
    /// It takes the look a behaviour gives it, from its front and its back side (see
    /// <see cref="BehaviourVisual.EntityLookAt"/>), or its own back (none).
    /// </summary>
    public void ShowBehaviourLook((Look Front, Look Back)? look)
    {
        if (Equals(_behaviourLook, look))
            return;

        _behaviourLook = look;
        UpdateSprite();
        OnSpriteMoved();
    }

    /// <summary>
    /// Its sprite is moved by the offset to cling to the other's, drawn in front of it (see
    /// <see cref="BehaviourVisual.Clinging"/>), or back where it stands (none).
    /// </summary>
    public void ShowClinging(Vector2 offset, EntityNode? to)
    {
        Renderer.Cling(offset, to?.Renderer);
        OnSpriteMoved();
    }

    /// <summary>Its sprite changed or moved where it stands: what is drawn around it follows.</summary>
    private void OnSpriteMoved() => VitalsBars.OnSpriteMoved();

    protected void UpdateVitalsPosition() => VitalsBars.UpdatePosition();

    /// <summary>
    /// Draws the entity with the look: a sprite's anchor (the look's own, or the one given for it) stands at the centre
    /// of the entity's area, mirrored with the sprite when it is flipped.
    /// </summary>
    protected void Show(Look look, bool isAnchorFlipped = false, Vector2? anchor = null)
    {
        switch (look)
        {
            case Patch patch:
                Renderer.Visible = false;
                _patch ??= EntityPatch.InstantiateAsChild(patch, this, Visual.AboveMapOverlays,
                    () => Context.Session.LoadingSavedGame);
                break;
            case Likeness:
                break; // Drawn once it is known whose
            case Sprite sprite:
                ShownSprite = sprite;
                Renderer.SetSprite(sprite, InstanceId.GetHashCode());
                var spriteAnchor = anchor ?? sprite.Anchor.ToGodotVector2();
                Renderer.UpdateSpriteOffset(EntitySize, isAnchorFlipped 
                    ? new Vector2(Renderer.SpriteSize.X - spriteAnchor.X, spriteAnchor.Y) 
                    : spriteAnchor);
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
            Renderer.ShowOverlay(overlay.Sprite, overlay.Below, InstanceId.GetHashCode());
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
            IsShownMoving = false;
            FinishedMoving(this);
            if (_goesOnceMoved)
                Go();
            return;
        }

        MoveToNextTarget();
    }
    
    protected virtual void MoveToNextTarget()
    {
        var nextMoveTarget = _moveGlobalPositionPath.First();
        _moveGlobalPositionPath.Remove(nextMoveTarget);
        if (CurrentTileDuringMovement.Count > 1 
            && CurrentTileDuringMovement[0].Equals(CurrentTileDuringMovement[1]) is false)
            StepStarted(this);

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
