using LowAgeCommon;

namespace LowAgeCore;

public static class MovementRules
{
    /// <summary>
    /// Length of a diagonal step (square root of two).
    /// </summary>
    public const float DiagonalCost = 1.41421356237309504880168872420969808f;

    /// <summary>
    /// Movement spent along a path (its first tile is where the unit starts): each step's length (1, or
    /// <see cref="DiagonalCost"/> diagonally) times the weight of the tile it enters.
    /// </summary>
    public static float CostOf(IList<Tile> path)
    {
        if (path.Count <= 1)
            return 0f;

        var cost = 0f;
        for (var i = 1; i < path.Count; i++)
        {
            var previousTile = path[i - 1];
            var currentTile = path[i];

            var length = previousTile.Position.IsDiagonalTo(currentTile.Position)
                ? DiagonalCost
                : 1f;

            cost += length * currentTile.Point.Weight;
        }

        return cost;
    }

    /// <summary>
    /// Bonus added to movement/search ranges.
    /// TODO: 0.5 is added for smoother corners to align with circles from IShape, decide if this is needed.
    /// Argument against: not moving straight diagonally is more cost-effective, which is not intuitive for the
    /// player. This bonus could be added for units with 1 movement only.
    /// </summary>
    public const float SearchIncrement = 0.5f;
}
