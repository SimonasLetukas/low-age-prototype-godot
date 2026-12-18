namespace LowAgeVisualData;

/// <summary>
/// Where the tiles of an image are and what each of them connects to: a block of tiles, which can be repeated to the
/// right with further variants, and the centre tiles in the rows below it, as wide as the image.
/// </summary>
/// <param name="Id">The name the looks refer to.</param>
/// <param name="Match">Whether the tiles connect through their sides or their corners.</param>
/// <param name="Block">The rows of the block; null is a free cell. Empty when there are only centre tiles.</param>
/// <param name="Centre">What the centre tiles connect to; null when the layout has none.</param>
public sealed record TileLayout(TileLayoutId Id, TileMatch Match, IList<IList<TileConnections?>> Block,
    TileConnections? Centre)
{
    /// <summary>The tiles of a look in this layout.</summary>
    /// <param name="look">The look whose image is read.</param>
    /// <param name="columns">The image's width in tiles.</param>
    /// <param name="rows">The image's height in tiles.</param>
    /// <exception cref="ArgumentException">The image doesn't fit the layout.</exception>
    public IList<LookTile> TilesOf(TileLook look, int columns, int rows)
    {
        var blockColumns = Block.Count == 0 ? 1 : Block[0].Count;
        var centres = Centre is null ? 0 : look.Centres;
        var neededRows = Block.Count + (centres + columns - 1) / columns;
        if (columns % blockColumns != 0 || rows != neededRows)
            throw new ArgumentException($"{look.Image} has {columns}x{rows} tiles, but {Id} with {centres} centre " +
                                        $"tiles needs a multiple of {blockColumns} columns and {neededRows} rows.");
        if (look.Weights is not null && look.Weights.Count != centres)
            throw new ArgumentException($"{look.Image} has {look.Weights.Count} weights for {centres} centre tiles.");

        var tiles = new List<LookTile>();
        for (var row = 0; row < Block.Count; row++)
        for (var column = 0; column < columns; column++)
            if (Block[row][column % blockColumns] is { } connections)
                tiles.Add(new LookTile(column, row, connections, 1));

        for (var i = 0; i < centres; i++)
            tiles.Add(new LookTile(i % columns, Block.Count + i / columns, Centre!.Value, look.Weights?[i] ?? 1));

        return tiles;
    }
}
