using LowAgeCommon;

namespace MultipurposePathfinding;

/// <summary>
/// The steps of a mover with a <see cref="Passage"/>, over its team's graph: where the graph is right for it, the
/// graph's own steps; where it isn't, the same steps decided for the mover. A point the graph has passable is passable
/// for the mover too (a passage only adds); a point the graph has impassable is decided again for the passage
/// (<paramref name="isImpassableForMover"/>), and a diagonal step next to a point decided otherwise is decided again by
/// the corner rule, read with the mover's passability. A step costs what the graph would charge with the points'
/// terrain as the mover sees it, by the same formula (<see cref="DijkstraMap.Dijkstra.GetStepsFrom"/>). For a
/// <see cref="Body"/>, every point is decided again (what its members pass isn't what the graph's team passes), and a
/// step is taken only where every member can take its own.
/// </summary>
internal sealed class MoverSteps
{
    private readonly Graph _graph;
    private readonly Configuration _config;
    private readonly Func<Point, bool> _isImpassableForMover;
    private readonly bool _decidesEveryPoint;
    private readonly Func<Point, Point, bool>? _allowsStep;
    private readonly Dictionary<int, bool> _impassableById = new();

    public LowHighGroundConnector Connector { get; }
    public Team Team { get; }
    public PathfindingSize Size { get; }

    /// <param name="isImpassableForMover">Whether the mover can't pass a point of the graph that the graph has
    /// impassable (with <paramref name="decidesEveryPoint"/>, any point of the graph).</param>
    /// <param name="decidesEveryPoint">Whether the points the graph has passable are decided again too.</param>
    /// <param name="allowsStep">Whether the mover may take a step the graph has, on top of the graph's rules.</param>
    public MoverSteps(Graph graph, Configuration config, LowHighGroundConnector connector, Team team,
        PathfindingSize size, Func<Point, bool> isImpassableForMover, bool decidesEveryPoint = false,
        Func<Point, Point, bool>? allowsStep = null)
    {
        _graph = graph;
        _config = config;
        Connector = connector;
        Team = team;
        Size = size;
        _isImpassableForMover = isImpassableForMover;
        _decidesEveryPoint = decidesEveryPoint;
        _allowsStep = allowsStep;
    }

    /// <summary>Whether the mover can't pass the point (of its team's graph).</summary>
    public bool IsImpassable(Point point)
    {
        if (point.IsImpassable is false && _decidesEveryPoint is false)
            return false;

        if (_impassableById.TryGetValue(point.Id, out var impassable) is false)
        {
            impassable = _isImpassableForMover(point);
            _impassableById[point.Id] = impassable;
        }

        return impassable;
    }

    /// <summary>The steps from the point and what each costs, as <see cref="Graph.GetSteps"/> gives them.</summary>
    public IEnumerable<(Point To, float Cost)> GetSteps(Point from)
    {
        foreach (var (to, cost) in _graph.GetSteps(from, Connector, Team, Size))
        {
            if (_allowsStep?.Invoke(from, to) is false)
            {
                yield return (to, float.PositiveInfinity);
                continue;
            }

            if (DecidedOtherwise(from) is false && DecidedOtherwise(to) is false
                                                && DiagonalDecidedOtherwise(from, to) is false)
            {
                yield return (to, cost);
                continue;
            }

            var weight = GetConnectionWeight(from, to);
            yield return (to, weight * 0.5f * (WeightOfOrigin(from) + WeightOfDestination(to)));
        }
    }

    /// <summary>
    /// The one-directional weight of the connection from one point to its neighbour for the mover (see
    /// <see cref="Graph.GetConnectionWeight"/>): infinite without one.
    /// </summary>
    public float GetConnectionWeight(Point from, Point to)
    {
        if (_allowsStep?.Invoke(from, to) is false)
            return float.PositiveInfinity;

        if (DiagonalDecidedOtherwise(from, to) is false)
            return _graph.GetConnectionWeight(from, to, Connector, Team, Size);

        return _graph.HasConnection(from, to, Connector, Team, Size)
            ? _graph.GetDiagonalConnectionWeight(from, to, Connector, Team, Size, IsImpassable)
            : float.PositiveInfinity;
    }

    private bool DecidedOtherwise(Point point) => point.IsImpassable != IsImpassable(point);

    private bool DiagonalDecidedOtherwise(Point from, Point to)
    {
        if (from.Position.IsDiagonalTo(to.Position) is false)
            return false;

        return DecidedOtherwise(from) || DecidedOtherwise(to)
               || DecidedOtherwise(_graph.GetHighestPoint(new Vector2Int(from.Position.X, to.Position.Y), Connector,
                   Team, Size))
               || DecidedOtherwise(_graph.GetHighestPoint(new Vector2Int(to.Position.X, from.Position.Y), Connector,
                   Team, Size));
    }

    // As the Dijkstra weighs a point: the terrain of an impassable one counts as 1 when leaving it and as its
    // (infinite) weight when entering it
    private float WeightOfOrigin(Point point)
    {
        var terrain = TerrainIndex(point);
        return terrain == DijkstraMap.Terrain.Default.Value
            ? 1f
            : _config.TerrainWeights.GetValueOrDefault(terrain, float.PositiveInfinity);
    }

    private float WeightOfDestination(Point point)
        => _config.TerrainWeights.GetValueOrDefault(TerrainIndex(point), 1f);

    private int TerrainIndex(Point point) => DecidedOtherwise(point) is false
        ? point.CalculatedTerrainIndex
        : IsImpassable(point)
            ? _config.ImpassableIndex
            : point.UnoccupiedTerrainIndex;
}
