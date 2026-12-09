using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using Area = LowAgeCommon.Area;

public sealed partial class StructureNode : ActorNode, INodeFromBlueprint<Data.Structure>
{
    private const string ScenePath = @"res://app/shared/game/entities/StructureNode.tscn";
    public static StructureNode Instance() => CachedResources.Instantiate<StructureNode>(ScenePath);
    public static StructureNode InstantiateAsChild(Data.Structure blueprint, Node parentNode, Player player, GameContext context)
    {
        var structure = Instance();
        structure.Context = context;
        parentNode.AddChild(structure);
        
        structure.Player = player;
        structure.SetBlueprint(blueprint);
        
        return structure;
    }
    
    public override Area RelativeSize => Footprint.RelativeSize;
    public string? FlattenedSprite { get; private set; }
    public Vector2? FlattenedCenterOffset { get; private set; }
    public Core.Structure Structure => (Core.Structure)Entity;
    public StructureFootprint Footprint => Structure.Footprint;
    public Vector2Int CenterPoint => Footprint.CenterPoint;
    public IList<Area> WalkableAreasBlueprint => Footprint.WalkableAreas;
    public IEnumerable<Area> WalkableAreas => Footprint.WalkableAreasAt(EntityPrimaryPosition);
    public IEnumerable<Vector2Int> WalkablePositionsBlueprint => Footprint.WalkablePositions;
    public IEnumerable<Vector2Int> WalkablePositions => Footprint.WalkablePositionsAt(EntityPrimaryPosition);
    public IEnumerable<Vector2Int> NonWalkablePositions => EntityOccupyingPositions.Except(WalkablePositions);

    private Data.Structure Blueprint { get; set; } = null!;
    
    public void SetBlueprint(Data.Structure blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
        FlattenedSprite = blueprint.FlattenedSprite;
        FlattenedCenterOffset = Blueprint.FlattenedCenterOffset?.ToGodotVector2();

        Renderer.Initialize(this, false);
        UpdateSprite();
        UpdateVitalsPosition();
    }

    public override void SetRevealed(bool to)
    {
        if (IsRevealed() is false) 
            base.SetRevealed(to);
    }

    protected override void OnRotated() => Renderer.AdjustToRelativeSize(RelativeSize);

    protected override Core.Entity CreateEntity(Data.Entity blueprint) 
        => new Core.Structure((Data.Structure)blueprint, Player, InstanceId);

    public override bool CanBeMovedOnAt(Point point, Team forTeam)
    {
        if (WalkablePositions.Any(point.Position.Equals))
            return true;

        return base.CanBeMovedOnAt(point, forTeam);
    }

    public override bool CanBeMovedThroughAt(Point point, Team forTeam) => CanBeMovedOnAt(point, forTeam);
    
    protected override void UpdateVisuals()
    {
        base.UpdateVisuals();
        Renderer.SetSpriteVisibility(true);
        UpdateSprite();
        
        if (IsCompleted() is false || ClientState.Instance.Flattened is false) 
            return;
        
        if (FlattenedSprite is null || FlattenedCenterOffset is null)
        {
            Renderer.SetSpriteVisibility(false); 
            Renderer.SetIconVisibility(true);
            return;
        }

        Renderer.SetSpriteTexture(FlattenedSprite);
        AdjustSpriteOffset(FlattenedCenterOffset);
    }

    protected override void UpdateSprite()
    {
        var needsBackSprite = ActorRotation is IsometricRotation.TopLeft or IsometricRotation.TopRight;
        var needsFlipping = ActorRotation is IsometricRotation.BottomLeft or IsometricRotation.TopRight;
        
        var spriteLocation = needsBackSprite ? Blueprint.BackSideSprite : Blueprint.Sprite;
        if (spriteLocation.IsNotNullOrEmpty())
            Renderer.SetSpriteTexture(spriteLocation!);

        var offset = needsBackSprite
            ? Blueprint.BackSideCenterOffset.ToGodotVector2()
            : Blueprint.CenterOffset.ToGodotVector2();
        AdjustSpriteOffset(needsFlipping 
            ? new Vector2(Renderer.SpriteSize.X - offset.X, offset.Y)
            : offset);
        
        Renderer.FlipSprite(needsFlipping);
    }
}
