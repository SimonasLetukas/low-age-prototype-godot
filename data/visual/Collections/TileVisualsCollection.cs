namespace LowAgeVisualData.Collections;

/// <summary>The visuals of the terrain, in the order it is drawn: each on top of the ones before.</summary>
public static class TileVisualsCollection
{
    public static List<TileVisual> Get()
    {
        return
        [
            new TileVisual(TileId.Grass,
                new TileLook("res://assets/sprites/tiles/grass.png", TileLayoutId.Fill, Centres: 24, Weights:
                [
                    0.6f, 1, 1, 0.6f, 0.3f, 0.3f, 0.3f, 0.3f, 0.1f, 0.1f, 0.6f, 0.6f,
                    1, 1, 0.6f, 0.6f, 0.3f, 0.3f, 0.3f, 0.3f, 0.1f, 0.1f, 0.6f, 0.6f
                ])),
            new TileVisual(TileId.Celestium,
                new TileLook("res://assets/sprites/tiles/celestium.png", TileLayoutId.Fill, Centres: 8)),
            new TileVisual(TileId.Scraps,
                new TileLook("res://assets/sprites/tiles/scraps.png", TileLayoutId.Edges, Centres: 4)),
            new TileVisual(TileId.Marsh,
                new TileLook("res://assets/sprites/tiles/marsh.png", TileLayoutId.Edges, Centres: 12)),
            new TileVisual(TileId.Mountains,
                new TileLook("res://assets/sprites/tiles/mountains.png", TileLayoutId.Edges, Centres: 8)),
        ];
    }
}
