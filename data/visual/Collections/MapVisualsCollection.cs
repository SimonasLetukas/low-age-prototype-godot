namespace LowAgeVisualData.Collections;

/// <summary>The visuals of what is drawn on the map besides its content: fog, foundations, overlays and previews.</summary>
public static class MapVisualsCollection
{
    public static List<MapVisual> Get()
    {
        return
        [
            new MapVisual(LookId.Fog, new TileLook("res://assets/sprites/tiles/fog.png", TileLayoutId.Edges)),
            new MapVisual(LookId.Foundation,
                new TileLook("res://assets/sprites/tiles/foundation.png", TileLayoutId.Edges)),
            new MapVisual(LookId.WalkableFoundation,
                new TileLook("res://assets/sprites/tiles/walkable-foundation.png", TileLayoutId.Walkway)),
            new MapVisual(LookId.Available,
                new TileLook("res://assets/sprites/tiles/available.png", TileLayoutId.Edges)),
            new MapVisual(LookId.Path, new TileLook("res://assets/sprites/tiles/path.png", TileLayoutId.Single)),
            new MapVisual(LookId.TargetNormal,
                new TileLook("res://assets/sprites/tiles/target-normal.png", TileLayoutId.Single)),
            new MapVisual(LookId.TargetNormalHovering,
                new TileLook("res://assets/sprites/tiles/target-normal-hovering.png", TileLayoutId.Single)),
            new MapVisual(LookId.TargetMelee,
                new TileLook("res://assets/sprites/tiles/target-melee.png", TileLayoutId.Single)),
            new MapVisual(LookId.TargetMeleeHovering,
                new TileLook("res://assets/sprites/tiles/target-melee-hovering.png", TileLayoutId.Single)),
            new MapVisual(LookId.Preview, new TileLook("res://assets/sprites/tiles/preview.png", TileLayoutId.Edges)),
        ];
    }
}
