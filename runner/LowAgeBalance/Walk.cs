namespace LowAgeBalance;

/// <summary>
/// How far it is to walk on a map, as a player reads it off: over the terrain and around the structures standing there.
/// The structures are those of when it was made.
/// </summary>
public sealed class Walk
{
    private readonly Vector2Int _size;
    private readonly float[,] _costs;
    private readonly Dictionary<(Area, int), float[,]> _fields = [];

    public Walk(Game game)
    {
        var map = game.Map!;
        _size = map.Size;
        _costs = new float[_size.X, _size.Y];
        for (var x = 0; x < _size.X; x++)
        for (var y = 0; y < _size.Y; y++)
            _costs[x, y] = map.Grid.GetTile(new Vector2Int(x, y), false)?.Blueprint.MovementCost ?? float.PositiveInfinity;

        foreach (var structure in game.Entities.All.OfType<Structure>().Where(each => each.Lifecycle.IsOnEveryPeer))
        foreach (var position in structure.OccupyingPositions.Except(structure.Footprint.WalkablePositionsAt(structure.PrimaryPosition)))
            _costs[position.X, position.Y] = float.PositiveInfinity;
    }

    /// <summary>The Movement it takes to get next to the goal (or onto it); infinite when there is no way.</summary>
    /// <param name="size">How many tiles wide who walks is.</param>
    public float Distance(Vector2Int from, Area goal, int size = 1)
        => from.IsInBoundsOf(_size) ? To(goal, size)[from.X, from.Y] : float.PositiveInfinity;

    private float[,] To(Area goal, int size)
    {
        if (_fields.TryGetValue((goal, size), out var known))
            return known;

        var field = new float[_size.X, _size.Y];
        var open = new PriorityQueue<(int X, int Y), float>();
        for (var x = 0; x < _size.X; x++)
        for (var y = 0; y < _size.Y; y++)
        {
            field[x, y] = float.PositiveInfinity;
            if (Side.Gap(new Area(x, y, size, size), goal) > 1 || float.IsInfinity(CostAt(x, y, size)))
                continue;
            field[x, y] = 0;
            open.Enqueue((x, y), 0);
        }

        while (open.TryDequeue(out var at, out var spent))
        {
            if (spent > field[at.X, at.Y])
                continue;
            // Backwards: a step costs what the tile it enters does, which is the one the way goes on from
            var cost = CostAt(at.X, at.Y, size);
            for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
            {
                var (x, y) = (at.X + dx, at.Y + dy);
                if ((dx, dy) == (0, 0) || float.IsInfinity(CostAt(x, y, size))
                                       || float.IsInfinity(CostAt(x, at.Y, size)) || float.IsInfinity(CostAt(at.X, y, size)))
                    continue;
                var total = spent + cost * (dx != 0 && dy != 0 ? MovementRules.DiagonalCost : 1);
                if (total >= field[x, y])
                    continue;
                field[x, y] = total;
                open.Enqueue((x, y), total);
            }
        }

        return _fields[(goal, size)] = field;
    }

    /// <summary>The dearest tile under someone that wide.</summary>
    private float CostAt(int x, int y, int size)
    {
        if (x < 0 || y < 0 || x + size > _size.X || y + size > _size.Y)
            return float.PositiveInfinity;
        var cost = 0f;
        for (var i = 0; i < size; i++)
        for (var j = 0; j < size; j++)
            cost = Math.Max(cost, _costs[x + i, y + j]);
        return cost;
    }
}
