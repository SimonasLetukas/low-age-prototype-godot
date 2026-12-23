namespace LowAgeCore;

/// <summary>
/// A unit's move along a path, or a part of it (see <see cref="GameMap.MoveUnit"/>): the movement it spent, the tiles of
/// its path (one for each step, the first where it started) and what it dragged along over which tiles.
/// </summary>
public sealed record UnitMove(Unit Unit, float MovementSpent, IReadOnlyList<Tile> Tiles,
    (Doodad Doodad, IReadOnlyList<Tile> Tiles)? Dragged)
{
    /// <summary>
    /// Reports the tiles the unit and what it dragged left on the moves (<see cref="Entity.LeftTile"/>), the unit's
    /// first: the moves are the parts of one move, in order.
    /// </summary>
    public static void ReportLeftTiles(IReadOnlyList<UnitMove> moves)
    {
        if (moves.Count == 0)
            return;

        moves[0].Unit.ReportLeftTiles(moves.SelectMany(move => move.Tiles).ToList());
        foreach (var dragged in moves.Where(move => move.Dragged is not null)
                     .GroupBy(move => move.Dragged!.Value.Doodad))
            dragged.Key.ReportLeftTiles(dragged.SelectMany(move => move.Dragged!.Value.Tiles).ToList());
    }
}
