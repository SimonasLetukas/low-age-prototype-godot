using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// What a map is made of: where it comes from, its size, each tile's terrain and its starting areas (each free, or
/// reserved for a player). The session turns it into a <see cref="MapCreatedEvent"/> (see
/// <see cref="SessionCoordinator.CreateMap"/>); the engine reads its map images into one, tests write text grids.
/// </summary>
public sealed record MapDefinition(
    string Location,
    Vector2Int Size,
    IList<(Vector2Int Position, TileId Tile)> Tiles,
    IList<StartingArea> StartingAreas)
{
    /// <summary>
    /// Reads a map from a text grid, one character per tile, a row per line: <c>.</c> grass, <c>^</c> mountains,
    /// <c>~</c> marsh, <c>s</c> scraps, <c>c</c> celestium; start tiles are grass: a digit reserves them for the
    /// player with that stable id, <c>*</c> for whoever gets them. Adjacent start tiles of the same kind form square
    /// areas.
    /// </summary>
    public static MapDefinition FromTextGrid(string grid, string location = "text-grid")
    {
        var rows = grid.Replace("\r", "").Split('\n')
            .Select(row => row.Trim())
            .Where(row => row.Length > 0)
            .ToList();
        if (rows.Count == 0 || rows.Any(row => row.Length != rows[0].Length))
            throw new ArgumentException("A map's text grid needs rows of the same length.", nameof(grid));

        var tiles = new List<(Vector2Int, TileId)>();
        var startTiles = new SortedDictionary<char, List<Vector2Int>>();
        for (var y = 0; y < rows.Count; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                var position = new Vector2Int(x, y);
                var character = rows[y][x];
                tiles.Add((position, TileOf(character, position)));

                if (char.IsDigit(character) || character == '*')
                {
                    if (startTiles.ContainsKey(character) is false)
                        startTiles[character] = [];
                    startTiles[character].Add(position);
                }
            }
        }

        var startingAreas = startTiles
            .SelectMany(pair => pair.Value.ToSquareRects().Select(area =>
                new StartingArea(area, char.IsDigit(pair.Key) ? pair.Key - '0' : null)))
            .ToList();

        return new MapDefinition(location, new Vector2Int(rows[0].Length, rows.Count), tiles, startingAreas);
    }

    private static TileId TileOf(char character, Vector2Int position) => character switch
    {
        '.' or '*' => TileId.Grass,
        _ when char.IsDigit(character) => TileId.Grass,
        '^' => TileId.Mountains,
        '~' => TileId.Marsh,
        's' => TileId.Scraps,
        'c' => TileId.Celestium,
        _ => throw new ArgumentException($"Unknown map character '{character}' at {position}.")
    };
}

/// <summary>A starting area of a map, reserved for the player with the stable id or free (null).</summary>
public sealed record StartingArea(Area Area, int? PlayerStableId = null);
