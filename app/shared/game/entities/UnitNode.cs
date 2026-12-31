using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using CombatStat = LowAgeCore.CombatStat;

public sealed partial class UnitNode : ActorNode, INodeFromBlueprint<Data.Unit>
{
    private const string ScenePath = @"res://app/shared/game/entities/UnitNode.tscn";
    public static UnitNode Instance() => CachedResources.Instantiate<UnitNode>(ScenePath);
    /// <summary>
    /// Creates the view of a core unit (as a child of the given node) and initializes it from its blueprint.
    /// </summary>
    public static UnitNode InstantiateAsChild(Core.Unit unit, Node parentNode, GameContext context)
    {
        var node = Instance();
        node.Context = context;
        node.Entity = unit;
        parentNode.AddChild(node);
        
        node.SetBlueprint(unit.Blueprint);
        
        return node;
    }
    
    public bool IsPointOnHighGround { get => Unit.IsPointOnHighGround; private set => Unit.IsPointOnHighGround = value; }
    public int FinalYSpriteOffset { get; private set; }
    public CombatStat Movement => Unit.Movement;
    public override Tiles.TileInstance EntityPrimaryTile => GetHighestTiles([EntityPrimaryPosition])
        .WhereNotNull().Single();
    public override IList<Tiles.TileInstance> EntityOccupyingTiles => Context.Map.Grid.GetOccupiedTiles(Unit)
        .Select(tile => GetTile(tile.Position, tile.IsHighGroundTile))
        .WhereNotNull().ToList();

    private Data.Unit Blueprint { get; set; } = null!;
    
    public override void _Ready()
    {
        base._Ready();

        FinishedMoving += OnFinishedMoving;
    }

    public override void _ExitTree()
    {
        FinishedMoving -= OnFinishedMoving;
        
        base._ExitTree();
    }

    public Core.Unit Unit => (Core.Unit)Entity;

    public void SetBlueprint(Data.Unit blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;

        Renderer.Initialize(this, true);
        UpdateSprite();
        UpdateVitalsPosition();
    }

    public override void DropDownToLowGround()
    {
        base.DropDownToLowGround();

        UpdateVitalsPosition();
        
        Renderer.UpdateElevation(IsPointOnHighGround, GetTile(EntityPrimaryPosition, false)?.YSpriteOffset, null);
    }

    /// <summary>
    /// Where it stands now (unless it is shown moving there), drawn at the height of its tiles (see
    /// <see cref="HeightWithPointOn"/>).
    /// </summary>
    public void UpdateElevation()
    {
        if (GetTile(EntityPrimaryPosition, IsPointOnHighGround) is not { } point)
            return;

        var (isOnHighGround, offset) = HeightWithPointOn(point);
        Renderer.UpdateElevation(isOnHighGround, offset,
            GetEntitiesBelow().OrderByDescending(x => x.Renderer.ZIndex).FirstOrDefault());
        Renderer.AdjustElevationOffset();
        UpdateVitalsPosition();
    }

    /// <summary>
    /// How it is drawn with its point on the tile: on high ground when any tile of its footprint there is (that tile
    /// and the highest at its other positions, as <see cref="Core.TileGrid.GetOccupiedTiles"/> has them), at the height
    /// of the highest (decided, see <see cref="Core.Entity.IsOnHighGround"/>).
    /// </summary>
    private (bool IsOnHighGround, int YSpriteOffset) HeightWithPointOn(Tiles.TileInstance point)
    {
        var footprint = new Area(point.Position, Unit.Size).ToList()
            .Select(position => position.Equals(point.Position) ? point : GetHighestTiles([position]).SingleOrDefault())
            .WhereNotNull()
            .ToList();
        return (footprint.Any(tile => tile.Point.IsHighGround), footprint.Max(tile => tile.YSpriteOffset));
    }

    public override void MoveUntilFinished(IList<Vector2> globalPositionPath, IList<Tiles.TileInstance> path)
    {
        FinalYSpriteOffset = HeightWithPointOn(path.Last()).YSpriteOffset;
        
        base.MoveUntilFinished(globalPositionPath, path);
        
        UpdateVitalsPosition();
    }
    
    /// <inheritdoc/>
    /// <remarks>What it moved onto may be gone since (e.g. high ground), so its height is read anew.</remarks>
    public override void FinishMove()
    {
        if (GetTile(EntityPrimaryPosition, IsPointOnHighGround) is { } point)
            FinalYSpriteOffset = HeightWithPointOn(point).YSpriteOffset;

        base.FinishMove();
    }

    protected override void MoveToNextTarget()
    {
        var currentTile = CurrentTileDuringMovement.First();
        var nextTile = CurrentTileDuringMovement.ElementAt(1);

        SetRevealed(currentTile.IsVisibleTo(Players.Instance.Current));

        var (isOnHighGround, offset) = HeightWithPointOn(nextTile);
        Renderer.UpdateElevation(isOnHighGround, offset,
            GetEntitiesBelow().OrderByDescending(x => x.Renderer.ZIndex).FirstOrDefault());
        
        base.MoveToNextTarget();
    }

    protected override void UpdateVisuals()
    {
        base.UpdateVisuals();

        if (Selected || Hovered)
            return;
        
        if (IsCompleted() && ClientState.Instance.Flattened)
            SetTransparency(true);
    }

    
    
    private List<EntityNode> GetEntitiesBelow() => Unit.GetEntitiesBelow(Context.Map.Grid)
        .Select(entity => entity.ToNode())
        .ToList();
    
    private void OnFinishedMoving(EntityNode entity)
    {
        if (entity.Equals(this) is false)
            return;
        
        SetRevealed(EntityOccupyingTiles.Any(t => t.IsVisibleTo(Players.Instance.Current)));
        
        Renderer.UpdateElevation(
            Unit.IsOnHighGround, 
            FinalYSpriteOffset, 
            GetEntitiesBelow().OrderByDescending(x => x.Renderer.ZIndex).FirstOrDefault());
        
        UpdateVitalsPosition();
    }
}