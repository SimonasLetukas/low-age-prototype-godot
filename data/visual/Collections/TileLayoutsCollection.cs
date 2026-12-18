using static LowAgeVisualData.TileConnections;

namespace LowAgeVisualData.Collections;

/// <summary>The arrangements of tiles in images.</summary>
public static class TileLayoutsCollection
{
    public static List<TileLayout> Get()
    {
        return
        [
            new TileLayout(TileLayoutId.Edges, TileMatch.Sides,
                Block:
                [
                    [BottomLeft | BottomRight, TopLeft | BottomLeft | BottomRight, TopLeft | BottomLeft, BottomLeft],
                    [TopRight | BottomLeft | BottomRight, None, TopLeft | TopRight | BottomLeft, TopRight | BottomLeft],
                    [TopRight | BottomRight, TopLeft | TopRight | BottomRight, TopLeft | TopRight, TopRight],
                    [BottomRight, TopLeft | BottomRight, TopLeft, null]
                ],
                Centre: Sides),
            new TileLayout(TileLayoutId.Fill, TileMatch.Sides, Block: [], Centre: Sides),
            new TileLayout(TileLayoutId.Single, TileMatch.Sides, Block: [], Centre: None),
            new TileLayout(TileLayoutId.Walkway, TileMatch.Corners,
                Block:
                [
                    [Left | Right | Top],
                    [Left | Right | Bottom],
                    [Left | Right],
                    [Corners]
                ],
                Centre: null),
        ];
    }
}
