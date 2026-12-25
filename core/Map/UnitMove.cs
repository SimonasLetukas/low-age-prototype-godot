namespace LowAgeCore;

/// <summary>
/// A unit's move along a path, or a part of it (see <see cref="GameMap.MoveUnit"/>): the movement it spent, the tiles of
/// its path (one for each step, the first where it started) and what it carried along (the other members of its body,
/// what the body dragged) over which tiles.
/// </summary>
public sealed record UnitMove(Unit Unit, float MovementSpent, IReadOnlyList<Tile> Tiles,
    IReadOnlyList<(Entity Entity, IReadOnlyList<Tile> Tiles)> Dragged)
{
    /// <summary>
    /// Reports the tiles the unit and what it carried left on the moves (<see cref="Entity.LeftTile"/>), every tile of
    /// their footprints, the unit's first, then the others' in the order carried: the moves are the parts of one move, in
    /// order.
    /// </summary>
    public static void ReportLeftTiles(IReadOnlyList<UnitMove> moves, TileGrid grid)
    {
        if (moves.Count == 0)
            return;

        var unit = moves[0].Unit;
        unit.ReportLeftTiles(Footprints(moves.SelectMany(move => move.Tiles), unit.Size, grid));
        foreach (var dragged in moves.SelectMany(move => move.Dragged).GroupBy(each => each.Entity))
            dragged.Key.ReportLeftTiles(Footprints(dragged.SelectMany(each => each.Tiles), dragged.Key.Size, grid));
    }

    private static List<IReadOnlyList<Tile>> Footprints(IEnumerable<Tile> path, LowAgeCommon.Vector2Int size, 
        TileGrid grid) => path.Select(tile => grid.GetFootprint(tile, size)).ToList();
}
