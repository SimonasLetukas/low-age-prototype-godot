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

    public override void SetRevealed(bool to)
    {
        if (IsRevealed() is false) 
            base.SetRevealed(to);
    }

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

        Show(Visual.Flattened);
    }

    protected override void UpdateSprite()
    {
        var needsBackSide = ActorRotation is IsometricRotation.TopLeft or IsometricRotation.TopRight;
        var needsFlipping = ActorRotation is IsometricRotation.BottomLeft or IsometricRotation.TopRight;
        
        Show(needsBackSide ? Visual.BackSide ?? Visual.Look : Visual.Look, isAnchorFlipped: needsFlipping);
        Renderer.FlipSprite(needsFlipping);
    }
}
