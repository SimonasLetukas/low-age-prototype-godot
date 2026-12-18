using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

public static class MovementRules
{
    /// <summary>
    /// Length of a diagonal step (square root of two).
    /// </summary>
    public const float DiagonalCost = 1.41421356237309504880168872420969808f;

    /// <summary>
    /// Movement spent along a path (its first tile is where the unit starts): each step's weight times the movement
    /// cost of the tile it enters, whoever stands there (a unit can pass through its allies). A step weighs its length (1, or <see cref="DiagonalCost"/> diagonally) unless the step
    /// weights say otherwise (e.g. a climb, see <see cref="IPathfinding.GetStepWeight"/>).
    /// </summary>
    /// <param name="path">The tiles along the path.</param>
    /// <param name="stepWeights">The weight of each step (one fewer than the tiles), if not their lengths.</param>
    public static float CostOf(IList<Tile> path, IList<float>? stepWeights = null)
    {
        if (path.Count <= 1)
            return 0f;

        var cost = 0f;
        for (var i = 1; i < path.Count; i++)
        {
            var previousTile = path[i - 1];
            var currentTile = path[i];

            var stepWeight = stepWeights?[i - 1] 
                             ?? (previousTile.Position.IsDiagonalTo(currentTile.Position) ? DiagonalCost : 1f);

            cost += stepWeight * currentTile.Blueprint.MovementCost;
        }

        return cost;
    }

    /// <summary>
    /// How a unit with these climbing modifications climbs: the cheapest cost in each direction, not at all in a
    /// direction none of them allows.
    /// </summary>
    public static LowHighGroundConnector Climbing(IEnumerable<ClimbingModification> modifications)
    {
        var all = modifications.ToList();
        return new LowHighGroundConnector(
            all.Select(modification => modification.UpCost).OfType<int>().DefaultIfEmpty(int.MaxValue).Min(),
            all.Select(modification => modification.DownCost).OfType<int>().DefaultIfEmpty(int.MaxValue).Min());
    }

    /// <summary>
    /// Every way of climbing a unit can have with the content's climbing modifications (each cheapest up cost with
    /// each cheapest down cost, see <see cref="Climbing"/>), <see cref="LowHighGroundConnector.Default"/> first: the
    /// pathfinding keeps graphs for each.
    /// </summary>
    public static IList<LowHighGroundConnector> ClimbingConnectors(Blueprint content)
    {
        var modifications = content.Behaviours
            .OfType<Data.Buff>()
            .SelectMany(buff => buff.InitialModifications.OfType<ClimbingModification>())
            .ToList();
        var upCosts = modifications.Select(m => m.UpCost).OfType<int>().Append(int.MaxValue).Distinct();
        var downCosts = modifications.Select(m => m.DownCost).OfType<int>().Append(int.MaxValue).Distinct().ToList();

        return upCosts
            .SelectMany(up => downCosts.Select(down => new LowHighGroundConnector(up, down)))
            .OrderBy(connector => connector.Equals(LowHighGroundConnector.Default) ? 0 : 1)
            .ToList();
    }

    /// <summary>
    /// Bonus added to movement/search ranges.
    /// TODO: 0.5 is added for smoother corners to align with circles from IShape, decide if this is needed.
    /// Argument against: not moving straight diagonally is more cost-effective, which is not intuitive for the
    /// player. This bonus could be added for units with 1 movement only.
    /// </summary>
    public const float SearchIncrement = 0.5f;
}
