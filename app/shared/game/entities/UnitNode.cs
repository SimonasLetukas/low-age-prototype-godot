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
    
    public bool IsOnHighGround { get => Unit.IsOnHighGround; private set => Unit.IsOnHighGround = value; }
    public int FinalYSpriteOffset { get; private set; }
    public CombatStat Movement => Unit.Movement;
    public override Tiles.TileInstance EntityPrimaryTile => GetHighestTiles([EntityPrimaryPosition])
        .WhereNotNull().Single();
    public override IList<Tiles.TileInstance> EntityOccupyingTiles => IsOnHighGround
        ? GetHighestTiles(EntityOccupyingPositions).WhereNotNull().ToList()
        : base.EntityOccupyingTiles; 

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

        Unit.RestoreMovement();
        Renderer.Initialize(this, true);
        UpdateSprite();
        UpdateVitalsPosition();
    }

    public override void DropDownToLowGround()
    {
        base.DropDownToLowGround();

        IsOnHighGround = false;
        UpdateVitalsPosition();
        
        Renderer.UpdateElevation(IsOnHighGround, GetTile(EntityPrimaryPosition, false)?.YSpriteOffset, null);

        var vitalsAmount = HasShields 
            ? Shields!.MaxAmount + Health!.MaxAmount
            : Health?.MaxAmount ?? 0;
        var (damage, _) = Actor.GetDamage(Actor, vitalsAmount / 2, DamageType.Pure, true, false);
        Actor.AbsorbDamage(Actor, damage, false, false);
    }

    public override void MoveUntilFinished(IList<Vector2> globalPositionPath, IList<Tiles.TileInstance> path)
    {
        FinalYSpriteOffset = path.Last().YSpriteOffset;
        
        base.MoveUntilFinished(globalPositionPath, path);
        
        UpdateVitalsPosition();
    }
    
    protected override void MoveToNextTarget()
    {
        var currentTile = CurrentTileDuringMovement.First();
        var nextTile = CurrentTileDuringMovement.ElementAt(1);

        SetRevealed(currentTile.IsVisibleTo(Players.Instance.Current));

        Renderer.UpdateElevation(
            nextTile.Point.IsHighGround, 
            nextTile.YSpriteOffset, 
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
            IsOnHighGround, 
            FinalYSpriteOffset, 
            GetEntitiesBelow().OrderByDescending(x => x.Renderer.ZIndex).FirstOrDefault());
        
        UpdateVitalsPosition();
    }
}