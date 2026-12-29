using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using LowAgeVisualData;
using MultipurposePathfinding;
using Area = LowAgeCommon.Area;

public sealed partial class StructureNode : ActorNode, INodeFromBlueprint<Data.Structure>
{
    private const string ScenePath = @"res://app/shared/game/entities/StructureNode.tscn";
    public static StructureNode Instance() => CachedResources.Instantiate<StructureNode>(ScenePath);
    /// <summary>
    /// Creates the view of a core structure (as a child of the given node) and initializes it from its blueprint.
    /// </summary>
    public static StructureNode InstantiateAsChild(Core.Structure structure, Node parentNode, GameContext context)
    {
        var node = Instance();
        node.Context = context;
        node.Entity = structure;
        parentNode.AddChild(node);
        
        node.SetBlueprint(structure.Blueprint);
        
        return node;
    }
    
    public override Area RelativeSize => Footprint.RelativeSize;
    /// <summary>Whether the structure is drawn in the flattened view (otherwise its foundation and icon are).</summary>
    public bool HasFlattenedLook => Visual.Flattened is not null;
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

        Renderer.Initialize(this, false);
        UpdateSprite();
        UpdateVitalsPosition();
    }

    /// <summary>Once seen, it stays shown.</summary>
    protected override bool IsRevealedWhen(bool isTileSeen) => IsRevealed() || isTileSeen;

    protected override void OnRotated() => Renderer.AdjustToRelativeSize(RelativeSize);

    protected override void UpdateVisuals()
    {
        base.UpdateVisuals();
        Renderer.SetSpriteVisibility(true);
        UpdateSprite();
        
        if (IsCompleted() is false || ClientState.Instance.Flattened is false) 
            return;
        
        if (Visual.Flattened is null)
        {
            Renderer.SetSpriteVisibility(false); 
            Renderer.SetIconVisibility(true);
            return;
        }

        if (Visual.Flattened is Sprite flattened)
            Show(flattened, isAnchorFlipped: NeedsFlipping, anchor: FlattenedAnchor(flattened));
        else
            Show(Visual.Flattened);
    }

    private bool NeedsFlipping => ActorRotation is IsometricRotation.BottomLeft or IsometricRotation.TopRight;

    protected override void UpdateSprite()
    {
        var needsBackSide = ActorRotation is IsometricRotation.TopLeft or IsometricRotation.TopRight;
        
        Show(needsBackSide ? BackLook : FrontLook, isAnchorFlipped: NeedsFlipping);
        Renderer.FlipSprite(NeedsFlipping);
    }

    /// <summary>
    /// The flattened sprite's anchor for the structure's rotation, in the unflipped image. Its data anchor stands at the
    /// centre of the unrotated structure's area, like the front look's; the flattened look shows only the part that
    /// isn't walkable, so that part's centre in the image is kept on the centre of the tiles that aren't walkable, in
    /// every rotation (a flipped sprite sees the structure mirrored).
    /// </summary>
    private Vector2 FlattenedAnchor(Sprite flattened)
    {
        var unrotated = new Core.StructureFootprint(Blueprint);
        var partCentre = flattened.Anchor.ToGodotVector2() + ScreenOffsetOf(unrotated.RelativeSize, unrotated.Size);
        var offset = ScreenOffsetOf(RelativeSize, EntitySize);
        return partCentre - (NeedsFlipping ? new Vector2(-offset.X, offset.Y) : offset);
    }

    /// <summary>On screen, from the centre of an area of the given size to the centre of the part of it.</summary>
    private static Vector2 ScreenOffsetOf(Area part, Vector2Int size)
    {
        const float halfWidth = Constants.TileWidth / 2f;
        const float halfHeight = Constants.TileHeight / 2f;
        var tiles = part.Start.ToGodotVector2() + (part.Size.ToGodotVector2() - size.ToGodotVector2()) / 2;
        return tiles.X * new Vector2(halfWidth, halfHeight) + tiles.Y * new Vector2(-halfWidth, halfHeight);
    }
}
