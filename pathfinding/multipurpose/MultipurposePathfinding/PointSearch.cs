namespace MultipurposePathfinding;

/// <summary>
/// The search of a mover with a <see cref="Passage"/> or in a <see cref="Body"/>, and no <see cref="Follower"/>: a
/// Dijkstra over its points (a body's: its footprint's corners) along its own steps (<see cref="MoverSteps"/>), finding
/// the cheapest way to each point within the range. The points it reaches are available to it, also those it can only
/// pass (it stands only where it can, see
/// <see cref="IPathfinding.CanStandOn(Point, LowHighGroundConnector, Team, PathfindingSize, Guid?)"/>).
/// </summary>
internal sealed class PointSearch
{
    private readonly Dictionary<int, (float Cost, Point Point, Point? Previous)> _reached = new();
    private readonly List<Point> _available = [];

    public Point From { get; }
    public float Range { get; }
    public LowHighGroundConnector Connector { get; }
    public Team Team { get; }
    public PathfindingSize Size { get; }
    public Passage Passage { get; }
    public Body? Body { get; }

    /// <summary>The points reached within the range, in the order found (cheapest first).</summary>
    public IReadOnlyList<Point> Available => _available;

    private PointSearch(Point from, float range, LowHighGroundConnector connector, Team team, PathfindingSize size,
        Passage passage, Body? body)
    {
        From = from;
        Range = range;
        Connector = connector;
        Team = team;
        Size = size;
        Passage = passage;
        Body = body;
    }

    public static PointSearch Run(Point from, float range, Passage passage, MoverSteps steps, Body? body = null)
    {
        var search = new PointSearch(from, range, steps.Connector, steps.Team, steps.Size, passage, body);
        search.Run(steps);
        return search;
    }

    public bool IsFor(Point from, float range, LowHighGroundConnector connector, Team team, PathfindingSize size,
        Passage passage, Body? body = null)
        => From.Equals(from) && Range.Equals(range) && IsFor(connector, team, size, passage, body);

    public bool IsFor(LowHighGroundConnector connector, Team team, PathfindingSize size, Passage passage,
        Body? body = null)
        => Connector.Equals(connector) && Team.Equals(team) && Size.Equals(size) && Passage.Equals(passage)
           && Equals(Body, body);

    /// <summary>The cheapest path to the point from the mover's own point; empty when it wasn't reached.</summary>
    public IList<Point> FindPath(Point to)
    {
        if (_reached.TryGetValue(to.Id, out var reached) is false)
            return [];

        var path = new List<Point> { reached.Point };
        for (var previous = reached.Previous; previous is not null; previous = _reached[previous.Id].Previous)
            path.Add(previous);

        path.Reverse();
        return path;
    }

    private void Run(MoverSteps steps)
    {
        var settled = new HashSet<int>();
        var queue = new PriorityQueue<Point, float>();
        _reached[From.Id] = (0f, From, null);
        queue.Enqueue(From, 0f);

        while (queue.TryDequeue(out var point, out var cost))
        {
            if (settled.Add(point.Id) is false)
                continue;

            _available.Add(point);

            foreach (var (to, stepCost) in steps.GetSteps(point))
            {
                var nextCost = cost + stepCost;
                if (nextCost > Range
                    || settled.Contains(to.Id)
                    || (_reached.TryGetValue(to.Id, out var reached) && reached.Cost <= nextCost))
                    continue;

                _reached[to.Id] = (nextCost, to, point);
                queue.Enqueue(to, nextCost);
            }
        }
    }
}
